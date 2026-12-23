// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/melee.c,
// pickmele.c, src/uqm/build.c), Copyright the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
using System.Text.Json;
using Crateris.Core.Audio;
using Crateris.Core.Combat;
using Crateris.Core.Melee;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// Super Melee run by its host (stage 6d item 6), by its keys and its clock:
/// the setup screen, a battle's fades, picks, frames and game over, and back;
/// the attract start; F10 and Exit in each state; the pause; the setup left
/// to be kept; --melee-script; and what a guest who says hello is told.
/// </summary>
[Trait("Topic", "melee")]
public sealed class MeleeHostTests
{
    private const int Bottom = MeleeBattle.Bottom, Top = MeleeBattle.Top;
    private const int Frame = MeleeHost.FrameTicks;
    private const uint Seed = 77;

    private static MeleeTeam Team(string name, params MeleeShip[] ships) => MeleeTeam.Of(name, ships);

    private static MeleeSetup Sides(MeleeControl top, MeleeControl bottom, MeleeTeam? topTeam = null, MeleeTeam? bottomTeam = null) =>
        new(new MeleeSide(top, topTeam ?? Team("Tops", MeleeShip.Spathi, MeleeShip.Vux)),
            new MeleeSide(bottom, bottomTeam ?? Team("Bottoms", MeleeShip.Syreen, MeleeShip.Orz)));

    // The host with its screen's first turn over, which UQM's takes no key in.
    private static MeleeHost Host(MeleeSetup setup)
    {
        var m = new MeleeHost(new MeleeSetupScreen(setup, MeleeSetupScreenTests.Prebuilt, null, MeleeSetupScreenTests.Joystick,
            MeleeSetupScreenTests.Width, 0), WorldBattleTests.Kit(), () => Seed) { HostId = "the-host" };
        m.Advance(0);
        return m;
    }

    // Frames of the host's, a script's keys before each, until something's so.
    private static int Until(MeleeHost m, Func<bool> done, int limit = 2000, MeleeScript? script = null)
    {
        int frames = 0;
        while (!done())
        {
            Assert.True(++frames <= limit, $"not there in {limit} frames: {m.Phase}, {m.Setup.State}, {m.Pick?.State}");
            script?.Next(m);
            m.Advance(Frame);
        }
        return frames;
    }

    private static void Run(MeleeHost m, int frames)
    {
        for (int i = 0; i < frames; ++i)
            m.Advance(Frame);
    }

    /// <summary>A script played to its end, and the frames after its last step.</summary>
    private static void Play(MeleeHost m, string script, int limit = 20000)
    {
        var steps = MeleeScript.Parse(script);
        Until(m, () => steps.Done, limit, steps);
        steps.Next(m);   // the last keys let go
    }

    // The side's ship dies in the next frame, as damage leaves one: without crew, its life over.
    private static void Kill(MeleeHost m, int side) => Kill(m.Battle!, side);

    private static void Kill(MeleeBattle battle, int side)
    {
        var ship = battle.Sides[side].Flying!.Ship;
        ship.RaceDesc!.CrewLevel = 0;
        ship.Ship!.LifeSpan = 0;
        ship.Ship.StateFlags |= ElementFlags.NonSolid;
    }

    // From the setup screen to a pick asked for.
    private static MeleeHost InPick(MeleeSetup? setup = null)
    {
        var m = Host(setup ?? Sides(MeleeControl.Standard, MeleeControl.Human));
        Play(m, "select,until:pick");
        Assert.Equal(MeleePickState.Pick, m.Pick!.State);
        return m;
    }

    private static MeleeHost InBattle(MeleeSetup? setup = null)
    {
        var m = InPick(setup);
        Play(m, "fire,until:battle");
        Run(m, 30);
        Assert.Equal(MeleePickState.Battle, m.Pick!.State);
        return m;
    }

    private static MeleeHost AtGameOver(MeleeSetup? setup = null)
    {
        var m = InBattle(setup ?? Sides(MeleeControl.Standard, MeleeControl.Human, Team("One", MeleeShip.Vux)));
        Kill(m, Top);
        Until(m, () => m.Pick!.State == MeleePickState.Over);
        return m;
    }

    [Fact]
    public void ASoloMeleeGoesToItsEndAndBackToTheSetupScreen()
    {
        var m = Host(Sides(MeleeControl.Awesome, MeleeControl.Human));
        var log = new List<string>();
        m.Logged += log.Add;
        Assert.Equal(MeleePhase.Setup, m.Phase);
        // Two turns for the key and its confirmation, then the fade.
        var script = MeleeScript.Parse("select,until:pick,fire,until:over,none:50,select,until:setup");
        Until(m, () => m.Phase == MeleePhase.ToBattle, script: script);
        Assert.Null(m.Battle);
        long faded = m.Now;
        Until(m, () => m.Phase == MeleePhase.Battle, script: script);
        Assert.InRange(m.Now - faded, MeleeHost.FadeTime - Frame, MeleeHost.FadeTime + Frame);
        Assert.Equal(MeleePickState.FadeIn, m.Pick!.State);
        Assert.Equal((Seed, 0), m.BattleSoFar);
        // The player's ships do nothing: each picked by "?" as it's asked for, the computer wins.
        int asked = 0;
        int frames = 0;
        while (m.Pick?.State is not MeleePickState.Over)
        {
            Assert.True(++frames < 60000, "no end");
            if (m.Pick!.State == MeleePickState.Pick && m.Pick.CursorOf(Bottom) is { Done: false } && asked++ > 0)
            {
                m.Input.BattleKeyDown(0, BattleInput.Weapon);
                m.Advance(Frame);
                m.Input.BattleKeyUp(0, BattleInput.Weapon);
            }
            script.Next(m);
            m.Advance(Frame);
        }
        Assert.Empty(m.Results);   // its end isn't over yet
        var battle = m.Battle!;
        Assert.Same(battle.Sides[Top], battle.Winner);
        Until(m, () => m.Phase == MeleePhase.FromBattle, script: script);
        Assert.Same(battle, m.Battle);   // still there, as it fades
        long over = m.Now;
        Until(m, () => m.Phase == MeleePhase.Setup, script: script);
        Assert.InRange(m.Now - over, MeleeHost.FadeTime - Frame, MeleeHost.FadeTime + Frame);
        Assert.Null(m.Battle);
        Assert.Null(m.Pick);
        Assert.Equal(MeleeSetupState.Menu, m.Setup.State);
        Assert.Equal(MeleeOption.Battle, m.Setup.Option);

        var result = Assert.Single(m.Results);
        Assert.Equal((MeleePickOutcome.Finished, (int?)Top, Seed), (result.Outcome, result.Winner, result.Seed));
        Assert.Equal((MeleeControl.Human, "Bottoms", 0), (result.Sides[Bottom].Control, result.Sides[Bottom].Team, result.Sides[Bottom].Value));
        Assert.Equal(new[] { MeleeShip.Syreen, MeleeShip.Orz }, result.Sides[Bottom].Lost);
        Assert.Empty(result.Sides[Bottom].Left);
        Assert.Equal(MeleeControl.Awesome, result.Sides[Top].Control);
        Assert.Equal(battle.Sides[Top].StartingValue, result.Sides[Top].StartingValue);
        Assert.Equal(2, result.Sides[Top].Left.Count + result.Sides[Top].Lost.Count);
        Assert.True(result.Sides[Top].Value > 0);
        Assert.Equal(result.Frames, m.BattleSoFar.Frames);
        Assert.Contains(log, l => l.StartsWith("Melee: \"Tops\" (Awesome", StringComparison.Ordinal));
        Assert.Contains(log, l => l.StartsWith("Melee: \"Tops\" (top) wins", StringComparison.Ordinal));
        // And another after it.
        Play(m, "select,until:pick");
        Assert.Equal(1, m.BattlesOver);
    }

    [Fact]
    public void ComputersAloneStartAfterTenSecondsAndTheirGameOverLastsFour()
    {
        var m = Host(Sides(MeleeControl.Good, MeleeControl.Awesome, Team("a", MeleeShip.Vux), Team("b", MeleeShip.Syreen)));
        Until(m, () => m.Phase != MeleePhase.Setup);
        Assert.InRange(m.Now, MeleeSetupScreen.AttractDelay, MeleeSetupScreen.AttractDelay + 4 * Frame);
        Until(m, () => m.Pick is { State: MeleePickState.Pick });
        long picking = m.Now;
        Until(m, () => m.Pick is { State: MeleePickState.Battle });
        Assert.InRange(m.Now - picking, MeleePickScreen.ComputerDelay - Frame, MeleePickScreen.ComputerDelay + Frame);
        Until(m, () => m.Pick is { State: MeleePickState.Over }, 60000);
        long over = m.Now;
        Until(m, () => m.Phase == MeleePhase.FromBattle);
        Assert.InRange(m.Now - over, MeleePickScreen.OverTime - Frame, MeleePickScreen.OverTime + Frame);
        Until(m, () => m.Phase == MeleePhase.Setup);
        // Left alone it goes on: the next battle ten seconds on.
        long back = m.Now;
        Until(m, () => m.Phase != MeleePhase.Setup);
        Assert.InRange(m.Now - back, MeleeSetupScreen.AttractDelay, MeleeSetupScreen.AttractDelay + 4 * Frame);
    }

    [Fact]
    public void AKeyOnTheMenuPutsOffTheComputersStart()
    {
        var m = Host(Sides(MeleeControl.Good, MeleeControl.Awesome));
        Run(m, 200);
        Play(m, "down");
        long moved = m.Now;
        Until(m, () => m.Phase != MeleePhase.Setup);
        Assert.InRange(m.Now - moved, MeleeSetupScreen.AttractDelay - 2 * Frame, MeleeSetupScreen.AttractDelay + 4 * Frame);
    }

    /// <summary>Each of UQM's loops at its own pace, whatever the time comes in.</summary>
    [Theory]
    [InlineData(Frame)]
    [InlineData(1)]
    [InlineData(1000)]
    public void EachLoopTakesItsTurnsAtUqmsRates(int ticks)
    {
        List<long> Turns(MeleeHost m, int count)
        {
            var at = new List<long>();
            void Turned() => at.Add(m.Now);
            m.Turned += Turned;
            for (int i = 0; at.Count < count; ++i)
            {
                Assert.True(i < 20000, "no turns");
                m.Advance(ticks);
            }
            m.Turned -= Turned;
            return at;
        }
        void Paced(int sleep, MeleeHost m)
        {
            var at = Turns(m, 10);
            Assert.All(at.Skip(1).Zip(at, (next, turn) => next - turn), gap => Assert.Equal(sleep, gap));
        }

        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Human));
        Paced(28, m);
        Play(m, "f10,none:3");
        Assert.NotNull(m.Quit);
        Paced(28, m);
        m = Host(Sides(MeleeControl.Standard, MeleeControl.Human));
        Play(m, "up,up,select,none:2");
        Assert.Equal(MeleeSetupState.SaveProblem, m.Setup.State);
        Paced(21, m);
        Paced(7, InPick(Sides(MeleeControl.Human, MeleeControl.Human)));
        m = InBattle();
        Paced(35, m);
        m.AskQuit();
        Run(m, 3);
        Paced(28, m);
    }

    /// <summary>The battle is the one a <see cref="MeleeBattle"/> run by hand from the seed is: a frame each 35 ticks, nothing else in it.</summary>
    [Fact]
    public void TheBattleIsTheSeedsAFrameAt24ASecond()
    {
        var setup = Sides(MeleeControl.Good, MeleeControl.Standard);
        var alone = MeleeBattle.Start(setup, WorldBattleTests.Kit(), Seed);
        var m = Host(setup);
        int frames = 0, turns = 0, ran = 0;
        m.Turned += () =>
        {
            if (m.Phase != MeleePhase.Battle || m.BattleSoFar.Frames == frames)
                return;
            Assert.Equal(++frames, m.BattleSoFar.Frames);
            for (int side = 0; side < 2; ++side)
            {
                if (alone.Picking.Contains(side))
                    alone.PickRandom(side);
            }
            alone.Step(_ => BattleInput.None);
            Assert.Equal(alone.Battle.Random.Seed, m.Battle!.Battle.Random.Seed);
        };
        Play(m, "select,until:battle");
        while (!alone.Over)
        {
            Assert.True(++turns < 60000, "no end");
            bool flying = m.Pick!.State == MeleePickState.Battle && m.Battle!.Picking.Count == 0;
            int before = m.BattleSoFar.Frames;
            m.Advance(Frame);
            if (!flying || m.Pick!.State != MeleePickState.Battle)
                continue;
            ++ran;
            Assert.Equal(1, m.BattleSoFar.Frames - before);
        }
        Assert.True(ran > 100);
        Assert.Equal(alone.Sides.Select(s => s.Value), m.Battle!.Sides.Select(s => s.Value));
    }

    /// <summary>A battle UQM's own code fought (tests/golden/battle-melee.json), fought by the host from its seed: as many frames, the same ships left.</summary>
    [ContentTheory]
    [InlineData("standard-3")]
    [InlineData("good-5")]
    [InlineData("awesome-3")]
    public void TheHostsBattleIsUqms(string name)
    {
        var recorded = MeleeReplay.Recorded(name);
        var setup = MeleeReplay.Setup(recorded.GetProperty("input"));
        var m = new MeleeHost(new MeleeSetupScreen(setup, MeleeSetupScreenTests.Prebuilt, null, null, null, 0), BattleReplay.Kit.Value,
            () => recorded.GetProperty("input").GetProperty("seed").GetUInt32());
        m.Advance(0);
        Play(m, "select,until:over");
        Assert.Equal(recorded.GetProperty("frames").GetArrayLength() - 1, m.BattleSoFar.Frames);
        for (int side = 0; side < 2; ++side)
            Assert.Equal(recorded.GetProperty("over")[side][1].Ints(), m.Battle!.Sides[side].Fleet.Where(f => !f.CrossedOut).Select(f => f.Slot));
    }

    // ------------------------------------------------------------ the keys

    [Fact]
    public void ThePlayersKeysFlyTheirShipFromTheFirstFrameHeldOrNot()
    {
        // A key held since the pick turns the ship picked, as UQM's one state of the keys has it.
        var m = InPick(Sides(MeleeControl.Human, MeleeControl.Human));   // the top's player never touches theirs, once picked
        m.Input.BattleKeyDown(1, BattleInput.Weapon);
        m.Input.BattleKeyDown(0, BattleInput.Weapon);
        m.Input.BattleKeyDown(0, BattleInput.Right);
        Until(m, () => m.Pick!.State == MeleePickState.Battle && m.BattleSoFar.Frames > 0);
        m.Input.BattleKeyUp(0, BattleInput.Weapon);
        m.Input.BattleKeyUp(1, BattleInput.Weapon);
        var ship = m.Battle!.Sides[Bottom].Flying!.Ship;
        Until(m, () => (ship.ShipInputState & StatusFlags.Right) != 0, 5);
        Run(m, 60);
        Assert.Equal(StatusFlags.Right, ship.ShipInputState & (StatusFlags.Right | StatusFlags.Left | StatusFlags.Weapon));
        m.Input.BattleKeyUp(0, BattleInput.Right);
        Run(m, 2);
        Assert.Equal(default(StatusFlags), ship.ShipInputState & StatusFlags.Right);
        // Pressed and let go between two frames, a key still counts for the next.
        m.Input.BattleKeyDown(0, BattleInput.Left);
        m.Input.BattleKeyUp(0, BattleInput.Left);
        m.Advance(Frame);
        Assert.Equal(StatusFlags.Left, ship.ShipInputState & StatusFlags.Left);
        // The other set is the other side's.
        m.Input.BattleKeyDown(1, BattleInput.Right);
        Run(m, 3);
        Assert.Equal(default(StatusFlags), ship.ShipInputState & StatusFlags.Right);
    }

    [Theory]
    [InlineData(MeleeControl.Human, MeleeControl.Standard, 0, 0)]   // alone at the top, the first player's keys
    [InlineData(MeleeControl.Standard, MeleeControl.Human, 0, 1)]
    [InlineData(MeleeControl.Human, MeleeControl.Human, 0, 1)]
    public void EachSidesPlayerHasTheirKeys(MeleeControl top, MeleeControl bottom, int bottomKeys, int topKeys)
    {
        var m = Host(Sides(top, bottom));
        Assert.Equal((bottomKeys, topKeys), (m.KeySetOf(Bottom), m.KeySetOf(Top)));
        Play(m, "select,until:pick");
        foreach (int side in new[] { Bottom, Top })
        {
            if (m.Battle!.Sides[side].Computer)
                continue;
            Assert.Equal((0, MeleePickScreen.Columns, false), m.Pick!.CursorOf(side));
            m.Input.BattleKeyDown(m.KeySetOf(side), BattleInput.Left);
            Run(m, 1);
            m.Input.BattleKeyUp(m.KeySetOf(side), BattleInput.Left);
            Run(m, 1);
            Assert.Equal((0, MeleePickScreen.Columns - 1, false), m.Pick!.CursorOf(side));
        }
        // Each picks their first ship, and flies it.
        foreach (int side in new[] { Bottom, Top })
        {
            if (m.Battle!.Sides[side].Computer)
                continue;
            m.Input.BattleKeyDown(m.KeySetOf(side), BattleInput.Right);
            Run(m, 1);
            m.Input.BattleKeyUp(m.KeySetOf(side), BattleInput.Right);
            m.Input.BattleKeyDown(m.KeySetOf(side), BattleInput.Weapon);
            Run(m, 1);
            m.Input.BattleKeyUp(m.KeySetOf(side), BattleInput.Weapon);
        }
        Until(m, () => m.BattleSoFar.Frames > 5);
        foreach (int side in new[] { Bottom, Top })
        {
            if (m.Battle!.Sides[side].Computer)
                continue;
            m.Input.BattleKeyDown(m.KeySetOf(side), BattleInput.Thrust);
            Run(m, 2);
            Assert.All(m.Battle.Sides.Where(s => !s.Computer), s =>
                Assert.Equal(s.Number == side, (s.Flying!.Ship.ShipInputState & StatusFlags.Thrust) != 0));
            m.Input.BattleKeyUp(m.KeySetOf(side), BattleInput.Thrust);
            Run(m, 2);
        }
    }

    // ------------------------------------------------------------ two players at one keyboard (stage 6d item 9)

    // Both players' keys as they're to stand: those that change go down or come up.
    private static void Hold(MeleeHost m, BattleInput[] held, BattleInput first, BattleInput second)
    {
        for (int set = 0; set < 2; ++set)
        {
            var now = set == 0 ? first : second;
            m.Input.BattleKeyUp(set, held[set] & ~now);
            m.Input.BattleKeyDown(set, now & ~held[set]);
            held[set] = now;
        }
    }

    /// <summary>Two players pick in the same frame, each with their own keys, and fly the battle to its end, both sets down at once: frame for frame the battle stepped by hand with those keys.</summary>
    [Fact]
    public void TwoPlayersAtOneKeyboardPickAndFlyInTheSameFrames()
    {
        var setup = Sides(MeleeControl.Human, MeleeControl.Human, Team("Tops", MeleeShip.Spathi, MeleeShip.Vux, MeleeShip.Orz), Team("Bottoms", MeleeShip.Syreen, MeleeShip.Orz));
        var alone = MeleeBattle.Start(setup, WorldBattleTests.Kit(), Seed);
        var m = Host(setup);
        Play(m, "select,until:pick");
        // The top's cursor right to its first ship, the bottom's left to its "?"'s other side and back, at once.
        var held = new BattleInput[2];
        void Tap(BattleInput first, BattleInput second)
        {
            Hold(m, held, first, second);
            Run(m, 1);
            Hold(m, held, 0, 0);
            Run(m, 1);
        }
        Tap(BattleInput.Left, BattleInput.Right);
        Assert.Equal(((0, 6, false), (0, 0, false)), (m.Pick!.CursorOf(Bottom)!.Value, m.Pick.CursorOf(Top)!.Value));
        Tap(BattleInput.Down, BattleInput.Down);
        Assert.Equal(((1, 6, false), (1, 0, false)), (m.Pick.CursorOf(Bottom)!.Value, m.Pick.CursorOf(Top)!.Value));
        Tap(BattleInput.Thrust, BattleInput.Thrust);
        Tap(BattleInput.Right, BattleInput.None);
        Assert.Equal(((0, 7, false), (0, 0, false)), (m.Pick.CursorOf(Bottom)!.Value, m.Pick.CursorOf(Top)!.Value));
        int frames = 0, both = 0;
        // Keys that differ between the two and change in the same frames.
        BattleInput Keys(int side, int frame) => (frame + 20 * side) % 60 < 12 ? BattleInput.Left | BattleInput.Weapon
            : (frame * (side + 2)) % 24 < 9 ? BattleInput.Thrust | BattleInput.Weapon : (frame + side) % 90 < 5 ? BattleInput.Special : BattleInput.Thrust;
        m.Turned += () =>
        {
            if (m.Phase != MeleePhase.Battle || m.BattleSoFar.Frames == frames)
                return;
            Assert.Equal(frames + 1, m.BattleSoFar.Frames);
            foreach (int side in alone.Picking.ToArray())
                Assert.True(frames == 0 && side == Top ? alone.Pick(side, 0) : alone.PickRandom(side));
            alone.Step(side => held[side]);
            ++frames;
            Assert.Equal(alone.Battle.Random.Seed, m.Battle!.Battle.Random.Seed);
            for (int side = 0; side < 2; ++side)
            {
                Assert.Equal(alone.Sides[side].Value, m.Battle.Sides[side].Value);
                Assert.Equal(alone.Sides[side].Flying?.Ship.ShipInputState, m.Battle.Sides[side].Flying?.Ship.ShipInputState);
            }
            if (m.Battle.Sides.All(s => s.Flying?.Ship is { } ship && (ship.ShipInputState & StatusFlags.Thrust) != 0))
                ++both;
        };
        Hold(m, held, BattleInput.Weapon, BattleInput.Weapon);
        Run(m, 1);
        Assert.Empty(m.Battle!.Picking);
        for (int turns = 0; m.Pick.State != MeleePickState.Over; ++turns)
        {
            Assert.True(turns < 60000, "no end");
            if (m.Pick.State == MeleePickState.Pick)
            {   // whoever lost a ship picks "?" with their own keys: the other's do nothing for them
                var asked = m.Battle!.Picking.ToArray();
                foreach (int side in asked)
                    Hold(m, held, side == Top ? BattleInput.Weapon : 0, side == Bottom ? BattleInput.Weapon : 0);
                if (asked.Length == 1)
                {
                    Run(m, 3);
                    Assert.Equal(asked, m.Battle.Picking);
                }
                Hold(m, held, 0, 0);
                Run(m, 1);
                Hold(m, held, asked.Contains(Bottom) ? BattleInput.Weapon : 0, asked.Contains(Top) ? BattleInput.Weapon : 0);
                Run(m, 1);
                Assert.Empty(m.Battle.Picking);
            }
            if (m.Pick.State == MeleePickState.Battle && frames % 300 == 299 && m.Battle!.Sides.All(s => s.Flying is not null))
            {   // (they'd fly round each other for ever)
                Kill(m, frames / 300 % 2);
                Kill(alone, frames / 300 % 2);
            }
            Hold(m, held, Keys(Bottom, frames), Keys(Top, frames));
            m.Advance(Frame);
        }
        Assert.True(alone.Over);
        Assert.True(both > 50, $"{both} frames of both");
        Assert.InRange(m.Battle!.Sides[Bottom].Fleet.Concat(m.Battle.Sides[Top].Fleet).Count(f => f.CrossedOut), 2, 5);
        // One Enter for them both leaves the game over.
        Hold(m, held, 0, 0);
        Run(m, 5);
        Play(m, "select,until:setup");
    }

    /// <summary>The same by two scripts side by side, --melee-script and --melee-script2, to a battle's end: the second player's scouts blow themselves up (which the test's own graphics don't count to).</summary>
    [ContentFact]
    public void TwoScriptsFlyAMeleeToItsEnd()
    {
        var setup = Sides(MeleeControl.Human, MeleeControl.Human, Team("Scouts", MeleeShip.Shofixti, MeleeShip.Shofixti), Team("Dread", MeleeShip.UrQuan));
        var m = new MeleeHost(new MeleeSetupScreen(setup, MeleeSetupScreenTests.Prebuilt, null, null, null, 0), BattleReplay.Kit.Value, () => Seed);
        m.Advance(0);
        const string glory = "until:pick,fire,until:battle,none:30,special:12,none:12,special:12,none:12,special:12";
        var first = MeleeScript.Parse("select,until:pick,fire,until:over,none:20,select,until:setup");
        var second = MeleeScript.Parse($"{glory},{glory}", keySet: 1).Afresh();
        for (int frames = 0; !(first.Done && second.Done); ++frames)
        {
            Assert.True(frames < 4000, $"no end: {m.Phase}, {m.Pick?.State}, {first.Done}, {second.Done}, {m.Results.Count}");
            first.Next(m);
            second.Next(m);
            m.Advance(Frame);
        }
        var result = Assert.Single(m.Results);
        Assert.Equal((MeleePickOutcome.Finished, Bottom), (result.Outcome, result.Winner));
        Assert.Equal((2, 0, MeleeControl.Human, MeleeControl.Human),
            (result.Sides[Top].Lost.Count, result.Sides[Bottom].Lost.Count, result.Sides[Top].Control, result.Sides[Bottom].Control));
    }

    /// <summary>In a pick the second player's keys are their side's alone, Exit theirs to choose too; a key both sets have is both players'.</summary>
    [Fact]
    public void EachPlayerPicksForTheirOwnSideAlone()
    {
        var m = InPick(Sides(MeleeControl.Human, MeleeControl.Human));
        m.Input.BattleKeyDown(1, BattleInput.Weapon);
        Run(m, 1);
        m.Input.BattleKeyUp(1, BattleInput.Weapon);
        Assert.Equal(new[] { Bottom }, m.Battle!.Picking);
        // Done, the top's keys move nothing.
        m.Input.BattleKeyDown(1, BattleInput.Left);
        Run(m, 1);
        m.Input.BattleKeyUp(1, BattleInput.Left);
        Assert.Equal((0, MeleePickScreen.Columns, false), m.Pick!.CursorOf(Bottom));
        Play(m, "fire,until:battle,none:10");
        // The top's ship lost, the second player gives the battle up by their Exit.
        Kill(m, Top);
        Until(m, () => m.Pick.State == MeleePickState.Pick);
        Assert.Equal(new[] { Top }, m.Battle.Picking);
        Play(m, "back,fire");
        Assert.Equal((0, MeleePickScreen.Columns, false), m.Pick.CursorOf(Top));
        Assert.Null(m.Quit);
        var second = MeleeScript.Parse("back,fire", keySet: 1);
        Until(m, () => second.Done, 20, second);
        second.Next(m);
        Assert.NotNull(m.Quit);
        Play(m, "menuleft,select,until:setup");
        Assert.Equal(MeleePickOutcome.GivenUp, m.Results.Single().Outcome);
        Assert.Null(m.Line);   // with nobody elsewhere nothing is said of players, as UQM's
    }

    // ------------------------------------------------------------ F10 and Exit

    [Fact]
    public void QuitOnTheMenuLeavesWithoutAsking()
    {
        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Human));
        Play(m, "down:80,none:1,select");
        Assert.Equal(MeleePhase.Closed, m.Phase);
        Assert.Null(m.Quit);
        Assert.Empty(m.Results);
        long now = m.Now;
        m.Advance(1000);   // nothing more, but the clock's
        Assert.Equal((MeleePhase.Closed, now + 1000), (m.Phase, m.Now));
    }

    // Each of the setup screen's states, and the keys to it.
    [Theory]
    [InlineData(MeleeSetupState.Menu, "none:1")]
    [InlineData(MeleeSetupState.Grid, "cancel")]
    [InlineData(MeleeSetupState.Pick, "cancel,select")]
    [InlineData(MeleeSetupState.Name, "cancel,up,up,down,down,select")]
    [InlineData(MeleeSetupState.Load, "up,select")]
    [InlineData(MeleeSetupState.SaveProblem, "up,up,select")]
    public void F10OnTheSetupScreenAsksAndYesLeaves(MeleeSetupState state, string keys)
    {
        var setup = Sides(MeleeControl.Standard, MeleeControl.Human);
        var m = Host(setup);
        // (the option above Battle! is the top side's Load, then its Save, which here has no folder to save in)
        Play(m, keys);
        Run(m, 3);
        Assert.Equal(state, m.Setup.State);
        var before = m.Setup.Option;
        Play(m, "f10,none:3");
        Assert.NotNull(m.Quit);
        Assert.Equal(MeleePhase.Setup, m.Phase);
        Assert.False(m.Quit!.Yes);
        // Under it the screen takes no key; No goes back to it as it was.
        Play(m, "up,down,select,none:3");
        Assert.Null(m.Quit);
        Assert.Equal((MeleePhase.Setup, state, before), (m.Phase, m.Setup.State, m.Setup.Option));
        Play(m, "f10,none:3,cancel,none:3");
        Assert.Equal((null, MeleePhase.Setup, state), (m.Quit, m.Phase, m.Setup.State));
        Play(m, "f10,none:3,menuright,select");
        Run(m, 2);
        Assert.Equal((MeleePhase.Closed, MeleeSetupState.Closed), (m.Phase, m.Setup.State));
        Assert.Null(m.Quit);
        // What was half done isn't in the setup to be kept.
        Assert.Equal(setup, m.Setup.Setup);
        Assert.False(m.SetupChanged);
    }

    [Fact]
    public void F10sQuestionSoundsItsKeysAndItsIdleTimeRunsOn()
    {
        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Good));
        var sounds = new List<MenuSound>();
        m.Turned += () => sounds.AddRange(m.Sounds);
        Run(m, 3);
        Play(m, "f10,none:3,menuleft,menuleft,select,none:2");
        Assert.Equal(new[] { MenuSound.Move, MenuSound.Move, MenuSound.Success }, sounds);
        Assert.Equal(MeleePhase.Setup, m.Phase);
        // UQM's idle time isn't counted afresh by the question.
        Until(m, () => m.Phase != MeleePhase.Setup);
        Assert.InRange(m.Now, MeleeSetupScreen.AttractDelay, MeleeSetupScreen.AttractDelay + 4 * Frame);
    }

    [Fact]
    public void F10InTheFadeToTheBattleIsAskedAsItStarts()
    {
        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Human));
        Play(m, "select");
        Until(m, () => m.Phase == MeleePhase.ToBattle);
        m.AskQuit();
        Until(m, () => m.Quit is not null, 60);
        Assert.Equal(MeleePhase.Battle, m.Phase);
        Play(m, "menuleft,select");
        Until(m, () => m.Phase == MeleePhase.FromBattle, 5);
        Until(m, () => m.Phase == MeleePhase.Setup);
        Assert.Equal(MeleePickOutcome.GivenUp, Assert.Single(m.Results).Outcome);
        // In the fade back: asked on the setup screen.
        Play(m, "select,until:pick,f10,none:4,menuleft,select");
        Until(m, () => m.Phase == MeleePhase.FromBattle, 5);
        m.AskQuit();
        Until(m, () => m.Quit is not null, 60);
        Assert.Equal(MeleePhase.Setup, m.Phase);
        Play(m, "menuleft,select");
        Until(m, () => m.Phase == MeleePhase.Closed, 5);
    }

    [Fact]
    public void BattlesInARowEachHaveTheirOwnSeedFramesAndQuestion()
    {
        uint seed = 100;
        var m = new MeleeHost(new MeleeSetupScreen(Sides(MeleeControl.Standard, MeleeControl.Human), MeleeSetupScreenTests.Prebuilt, null,
            MeleeSetupScreenTests.Joystick, MeleeSetupScreenTests.Width, 0), WorldBattleTests.Kit(), () => seed++);
        m.Advance(0);
        // F10 in the turn Battle! is confirmed: asked in the battle, once.
        bool asked = false;
        m.Turned += () =>
        {
            if (m.Setup.State != MeleeSetupState.Confirm || asked)
                return;
            asked = true;
            m.AskQuit();
        };
        Play(m, "select");
        Until(m, () => m.Quit is not null, 60);
        Assert.Equal((true, MeleePhase.Battle), (asked, m.Phase));
        Play(m, "select,until:pick,fire,until:battle");   // No
        Run(m, 30);
        Play(m, "f10,none:3,menuleft,select,until:setup");
        for (int i = 0; i < 20; ++i)
        {
            m.Advance(Frame);
            Assert.Null(m.Quit);
        }
        for (int battle = 1; battle < MeleeHost.MostResults + 2; ++battle)
            Play(m, "select,until:pick,f10,none:3,menuleft,select,until:setup");
        Assert.Equal((MeleeHost.MostResults + 2, MeleeHost.MostResults), (m.BattlesOver, m.Results.Count));
        Assert.Equal(Enumerable.Range(102, MeleeHost.MostResults), m.Results.Select(r => (int)r.Seed));
        Assert.All(m.Results, r => Assert.Equal((0, MeleePickOutcome.GivenUp), (r.Frames, r.Outcome)));
    }

    [Fact]
    public void AKeyHeldAsReallyQuitOpensOnTheSetupScreenDoesntAnswerIt()
    {
        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Human));
        m.Input.KeyDown(MenuKeys.Left);
        Run(m, 2);
        m.AskQuit();
        Until(m, () => m.Quit is not null, 5);
        Run(m, 60);
        Assert.False(m.Quit!.Yes);
    }

    [Fact]
    public void ASetupChangedInTheFadeIsTheNextBattles()
    {
        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Human, Team("One", MeleeShip.Vux)));
        Play(m, "select");
        Until(m, () => m.Phase == MeleePhase.ToBattle);
        Assert.True(m.Setup.Apply(new MeleeEdit.Ship(MeleePlace.Top, 0, MeleeShip.None)));
        Until(m, () => m.Pick?.State == MeleePickState.Pick);
        Assert.Equal(MeleeShip.Vux, m.Battle!.Sides[Top].Team[0]);
        Assert.True(m.Setup.Setup.Top.Team.IsEmpty);
    }

    [Fact]
    public void ABattleGivenUpGoesBackToTheSetupScreenWithoutAGameOver()
    {
        // F10 in the battle: No goes on with it, the battle standing still meanwhile; Yes gives it up.
        var m = InBattle();
        bool over = false;
        m.Turned += () => over |= m.Pick?.State == MeleePickState.Over;
        Play(m, "f10,none:3");
        Assert.NotNull(m.Quit);
        int frames = m.BattleSoFar.Frames;
        Run(m, 20);
        Assert.Equal(frames, m.BattleSoFar.Frames);
        Play(m, "select,none:3");
        Assert.Null(m.Quit);
        Assert.True(m.BattleSoFar.Frames > frames);
        Play(m, "f10,none:3,menuleft,select,none:1");
        Assert.Equal(MeleePhase.FromBattle, m.Phase);
        Until(m, () => m.Phase == MeleePhase.Setup);
        Assert.False(over);
        var result = Assert.Single(m.Results);
        Assert.Equal((MeleePickOutcome.GivenUp, null), (result.Outcome, result.Winner));
        Assert.Equal(new[] { 2, 2 }, result.Sides.Select(s => s.Left.Count));

        // Exit on the pick screen, under "?".
        Play(m, "select,until:pick,back,fire,none:3");
        Assert.NotNull(m.Quit);
        Play(m, "select,none:3");
        Assert.Equal((null, MeleePickState.Pick), (m.Quit, m.Pick!.State));
        Play(m, "fire,none:3,menuleft,select,none:1");
        Until(m, () => m.Phase == MeleePhase.Setup);
        Assert.False(over);
        Assert.Equal(new[] { MeleePickOutcome.GivenUp, MeleePickOutcome.GivenUp }, m.Results.Select(r => r.Outcome));
    }

    [Fact]
    public void F10sYesAtTheGameOverLeavesSuperMelee()
    {
        var m = AtGameOver();
        Play(m, "f10,none:3");
        Assert.NotNull(m.Quit);
        Play(m, "select,none:2");
        Assert.Equal((null, MeleePickState.Over), (m.Quit, m.Pick!.State));   // No: its own key isn't the game over's
        Play(m, "f10,none:3,menuleft,select,none:2");
        Assert.Equal((MeleePhase.Closed, MeleeSetupState.Closed), (m.Phase, m.Setup.State));
        var result = Assert.Single(m.Results);
        Assert.Equal((MeleePickOutcome.Quit, (int?)Bottom), (result.Outcome, result.Winner));
    }

    [Fact]
    public void ClosedFromOutsideItsOverWhereverItIs()
    {
        foreach (var m in new[] { Host(Sides(MeleeControl.Standard, MeleeControl.Human)), InPick(), InBattle(), AtGameOver() })
        {
            m.Close();
            Assert.Equal((MeleePhase.Closed, MeleeSetupState.Closed), (m.Phase, m.Setup.State));
            m.Close();
            m.AskQuit();
            Assert.False(m.TogglePause());
            Run(m, 5);
            Assert.Equal(MeleePhase.Closed, m.Phase);
            Assert.Null(m.Quit);
        }
        // With "Really Quit?" up too.
        var asked = InPick();
        Play(asked, "f10,none:3");
        Assert.NotNull(asked.Quit);
        asked.Close();
        Assert.Null(asked.Quit);
    }

    // ------------------------------------------------------------ the pause

    [Fact]
    public void F10BeforeThePauseOrAsItsKeysAreWaitedForIsAskedAfterIt()
    {
        foreach (bool pick in new[] { true, false })
        {
            foreach (bool before in new[] { true, false })
            {
                var m = pick ? InPick() : InBattle();
                if (before)
                    m.AskQuit();
                Assert.True(m.TogglePause());
                m.Input.KeyDown(MenuKeys.Down);
                Run(m, 30);
                Assert.True(m.TogglePause());
                Assert.False(m.TogglePause());   // not again until the key is let go, or it's waited long enough
                m.Advance(7);
                if (!before)
                    m.AskQuit();
                Until(m, () => m.Quit is not null, 60);
                Assert.Equal(MeleePhase.Battle, m.Phase);
            }
        }
    }

    [Fact]
    public void ThePauseHoldsAPickTheBattleAndTheGameOverButNotTheSetupScreenOrReallyQuit()
    {
        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Human));
        Run(m, 5);
        Assert.False(m.TogglePause());
        Assert.False(m.Paused);
        m.AskQuit();
        Run(m, 3);
        Assert.NotNull(m.Quit);
        Assert.False(m.TogglePause());

        // A pick: the player's keys do nothing, the computer hasn't picked.
        m = InPick();
        int turns = 0;
        m.Turned += () => ++turns;
        Assert.True(m.TogglePause());
        Assert.True(m.Paused);
        m.Input.BattleKeyDown(0, BattleInput.Weapon);
        m.Input.BattleKeyUp(0, BattleInput.Weapon);
        m.AskQuit();   // not heard
        long paused = m.Now;
        Run(m, 40);
        Assert.Equal((0, paused + 40 * Frame), (turns, m.Now));
        Assert.Equal((0, MeleePickScreen.Columns, false), m.Pick!.CursorOf(Bottom));
        Assert.Equal((0, MeleePickScreen.Columns, false), m.Pick.CursorOf(Top));
        // Lifted: the time has gone on, so the computer's half second is over; the key pressed under it is forgotten.
        Assert.True(m.TogglePause());
        Run(m, 2);
        Assert.False(m.Paused);
        Assert.True(m.Pick.CursorOf(Top) is { Done: true });
        Assert.Equal((0, MeleePickScreen.Columns, false), m.Pick.CursorOf(Bottom));
        Assert.Null(m.Quit);

        m = InBattle();
        m.TogglePause();
        int frames = m.BattleSoFar.Frames;
        Run(m, 100);
        Assert.Equal(frames, m.BattleSoFar.Frames);
        m.TogglePause();
        Run(m, 10);
        Assert.InRange(m.BattleSoFar.Frames, frames + 9, frames + 11);   // not the hundred at once

        // Under the battle's "Really Quit?" there's none.
        m.AskQuit();
        Run(m, 3);
        Assert.NotNull(m.Quit);
        Assert.False(m.TogglePause());

        // The game over's four seconds run on.
        m = AtGameOver(Sides(MeleeControl.Good, MeleeControl.Standard, Team("One", MeleeShip.Vux)));
        m.TogglePause();
        Run(m, 200);
        Assert.Equal(MeleePhase.Battle, m.Phase);
        m.TogglePause();
        Run(m, 2);
        Assert.Equal(MeleePhase.FromBattle, m.Phase);
    }

    [Fact]
    public void AfterThePauseTheKeysHeldAreWaitedForThenForgotten()
    {
        var m = InBattle();
        var ship = m.Battle!.Sides[Bottom].Flying!.Ship;
        m.Input.BattleKeyDown(0, BattleInput.Left);
        Run(m, 3);
        Assert.Equal(StatusFlags.Left, ship.ShipInputState & StatusFlags.Left);
        m.TogglePause();
        Run(m, 3);
        m.TogglePause();
        int frames = m.BattleSoFar.Frames;
        long lifted = m.Now;
        Until(m, () => m.BattleSoFar.Frames > frames, 20);
        Assert.InRange(m.Now - lifted, MeleeHost.ResumeTime, MeleeHost.ResumeTime + Frame);
        Run(m, 5);
        Assert.Equal(default(StatusFlags), ship.ShipInputState & StatusFlags.Left);   // still down, but to be pressed again
        m.Input.BattleKeyUp(0, BattleInput.Left);
        m.Input.BattleKeyDown(0, BattleInput.Left);
        Run(m, 2);
        Assert.Equal(StatusFlags.Left, ship.ShipInputState & StatusFlags.Left);
        // Let go in the pause, there's nothing to wait for.
        m.TogglePause();
        m.Input.BattleKeyUp(0, BattleInput.Left);
        Run(m, 3);
        m.TogglePause();
        frames = m.BattleSoFar.Frames;
        m.Advance(Frame);
        Assert.InRange(m.BattleSoFar.Frames, frames + 1, frames + 2);   // at once
    }

    [Fact]
    public void TheFadesRoundABattleCantBePaused()
    {
        // (The screen would stay black, the pause's picture under it.)
        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Human));
        Play(m, "select");
        Until(m, () => m.Phase == MeleePhase.ToBattle);
        Assert.False(m.TogglePause());
        Assert.False(m.Paused);
        Until(m, () => m.Phase == MeleePhase.Battle, 20);
        Assert.Equal(MeleePickState.FadeIn, m.Pick!.State);
        Assert.True(m.TogglePause());   // the first picks' own, which goes on to the boxes
        Run(m, 20);
        Assert.Equal((true, 0.0), (m.Paused, m.Black));
        m.TogglePause();
        Play(m, "until:pick,f10,none:3,menuleft,select");
        Until(m, () => m.Phase == MeleePhase.FromBattle, 5);
        Assert.False(m.TogglePause());
    }

    // ------------------------------------------------------------ the setup kept

    [Fact]
    public void TheSetupLeftIsWholeAndSaidToBeChanged()
    {
        var setup = Sides(MeleeControl.Standard, MeleeControl.Human);
        var m = Host(setup);
        Run(m, 2);
        Assert.False(m.SetupChanged);
        // A ship put in the third slot, the bottom's control changed, and a name half typed as it's closed.
        Play(m, "cancel,menuright,menuright,select");
        Assert.Equal(MeleeSetupState.Pick, m.Setup.State);
        Play(m, "menuright,select,cancel,down,down,down,select,none:2");
        Assert.Equal(MeleeControl.Standard, m.Setup.Setup.Bottom.Control);
        Assert.NotEqual(MeleeShip.None, m.Setup.Setup.Top.Team[2]);
        var changed = m.Setup.Setup;
        Assert.NotEqual(setup, changed);
        Assert.True(m.SetupChanged);
        Play(m, "cancel,down,down,select,type:Half,none:2");
        Assert.Equal(MeleeSetupState.Name, m.Setup.State);
        m.Close();
        Assert.Equal(changed, m.Setup.Setup);

        // Kept in the settings and read back, it's the setup the next one opens with.
        string path = Path.Combine(Path.GetTempPath(), "crateris-melee-host-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var file = ClientSettingsFile.Load(path, _ => true);
            Assert.True(file.Save(file.Settings with { Melee = m.Setup.Setup }, DateTime.UnixEpoch, out _));
            var back = ClientSettingsFile.Load(path, _ => true);
            Assert.Empty(back.Warnings);
            Assert.Equal(changed, back.Settings.Melee);
            Assert.Equal(changed, Host(back.Settings.Melee!).Setup.Setup);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ------------------------------------------------------------ guests

    [Fact]
    public void WhoeverMayntJoinIsToldWhyAndLetGo()
    {
        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Human));
        var log = new List<string>();
        m.Logged += log.Add;
        double now = 100;
        m.Clock = () => now;
        m.Connected(5);
        // The host's own id: they're there already.
        var welcome = m.Hello(5, Protocol.EncodeHandshake(new Protocol.Hello("the-host", "Guest", false)))!;
        Assert.Equal((JoinResult.AlreadyPresent, "That player is already connected.", GameMode.Melee), (welcome.Result, welcome.Message, welcome.Mode));
        Assert.Equal(Protocol.WelcomeAction.Leave, Protocol.OnWelcome(welcome, alreadyIn: false));
        Assert.False(m.InGame(5));
        Assert.Contains("Guest (the-host): refused (AlreadyPresent)", log);
        // Another version's is told of that, as a story game's host tells it; whatever its words, the client leaves.
        var other = m.Hello(6, Protocol.EncodeHandshake(new Protocol.Hello("guest", "Guest", false), Protocol.Version + 1))!;
        Assert.Equal(Protocol.VersionMismatch(Protocol.Version, Protocol.Version + 1), other.Message);
        Assert.Equal(Protocol.PlayerProblem("", "Guest"), m.Hello(6, Protocol.EncodeHandshake(new Protocol.Hello("", "Guest", false)))!.Message);
        // Something that isn't a hello closes its connection, and so does silence.
        Assert.Null(m.Hello(7, new byte[] { 1, 2 }));
        Assert.Null(m.Hello(8, Protocol.EncodeHandshake(new { nothing = 1 })));
        Assert.Equal(new long[] { 7, 8 }, m.TakePeersToDrop());
        Assert.Empty(m.TakePeersToDrop());
        now += HostConnections.HelloSeconds;
        m.HeldUp(1);
        Assert.Empty(m.TakePeersToDrop());
        now += 1;
        Assert.Equal(new long[] { 5 }, m.TakePeersToDrop());
        // One gone already isn't closed.
        m.Connected(9);
        m.GuestLeft(9);
        now += HostConnections.HelloSeconds;
        Assert.Empty(m.TakePeersToDrop());
    }

    // ------------------------------------------------------------ --melee-script

    [Theory]
    [InlineData("jump")]
    [InlineData("left:0")]
    [InlineData("left:x")]
    [InlineData("until:never")]
    [InlineData("type:")]
    [InlineData("left+jump:3")]
    [InlineData("none+left:3")]
    public void AScriptThatIsntOneIsRefused(string text) => Assert.Throws<ArgumentException>(() => MeleeScript.Parse(text));

    [Fact]
    public void AScriptTapsAndHoldsKeys()
    {
        // Taps one after another each act: three down from Battle!, the first two past Load and Save.
        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Human));
        Run(m, 1);
        Play(m, "down,down,down");
        Assert.Equal(MeleeOption.ControlsBottom, m.Setup.Option);
        // Held for two seconds, a key repeats.
        Play(m, "up:48");
        Assert.Equal(MeleeOption.ControlsTop, m.Setup.Option);
        // Held through two steps it's held on; what the second doesn't name is let go.
        m = InBattle();
        var ship = m.Battle!.Sides[Bottom].Flying!.Ship;
        var script = MeleeScript.Parse("left+thrust:5,left:5,none:2");
        var held = new List<StatusFlags>();
        int limit = 0;
        while (!script.Done)
        {
            Assert.True(++limit < 100);
            script.Next(m);
            m.Advance(Frame);
            held.Add(ship.ShipInputState & (StatusFlags.Left | StatusFlags.Thrust));
        }
        Assert.Equal(Enumerable.Repeat(StatusFlags.Left | StatusFlags.Thrust, 5).Concat(Enumerable.Repeat(StatusFlags.Left, 5))
            .Concat(Enumerable.Repeat(default(StatusFlags), 2)), held);
        // pause, both ways.
        Play(m, "pause,none:5");
        Assert.True(m.Paused);
        Play(m, "pause,none:5");
        Assert.False(m.Paused);
    }

    // ------------------------------------------------------------ what its view and its sound go by (item 7)

    [Fact]
    public void ItFadesAsUqmDoes()
    {
        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Human));
        const int half = MeleeHost.FadeTicks / 2;
        void Black(double want) => Assert.Equal(want, m.Black, 3);
        // The setup screen fades in with its turns running already.
        Black(1);
        m.Advance(half);
        Black(0.5);
        m.Advance(half);
        Black(0);
        // Out, then the first picks' boxes in, taking no key till they're up.
        Play(m, "select");
        double last = 0;
        Until(m, () =>
        {
            Assert.True(m.Phase != MeleePhase.ToBattle || m.Black >= last);
            last = m.Phase == MeleePhase.ToBattle ? m.Black : last;
            return m.Phase == MeleePhase.Battle;
        });
        Assert.InRange(last, 0.9, 1);   // as of its last frame
        Assert.Equal(MeleePickState.FadeIn, m.Pick!.State);
        Assert.InRange(m.Black, 0.9, 1);
        Until(m, () => m.Pick.State == MeleePickState.Pick);
        Black(0);
        Play(m, "fire,until:battle");
        Run(m, 10);
        Black(0);
        // The battle out, the setup screen in.
        Play(m, "f10,none:3,menuleft,select");
        Until(m, () => m.Phase == MeleePhase.FromBattle, 5);
        last = 0;
        Assert.InRange(m.Black, 0, 0.2);
        Until(m, () =>
        {
            last = m.Phase == MeleePhase.FromBattle ? m.Black : last;
            return m.Phase == MeleePhase.Setup;
        });
        Assert.InRange(last, 0.9, 1);
        Assert.InRange(m.Black, 0.9, 1);
        Run(m, 12);
        Black(0);
    }

    [Fact]
    public void ASoundIsHeardToItsEndBeforeABattleAndAfterAPick()
    {
        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Human));
        bool any = true, menu = true;
        var asked = new List<bool>();
        m.SoundPlaying = all =>
        {
            asked.Add(all);
            return all ? any : menu;
        };
        Play(m, "select");
        Until(m, () => m.Phase == MeleePhase.ToBattle);
        Assert.Empty(asked);
        Run(m, 60);   // the fade is long over
        Assert.Equal((MeleePhase.ToBattle, 1.0), (m.Phase, m.Black));
        Assert.All(asked, Assert.True);
        Assert.InRange(asked.Count, 60 * Frame / MeleeHost.SoundSleep - 14, 60 * Frame / MeleeHost.SoundSleep);
        any = false;
        Run(m, 2);
        Assert.Equal(MeleePhase.Battle, m.Phase);
        asked.Clear();
        Play(m, "until:pick,fire");
        Until(m, () => m.Battle!.Picking.Count == 0);   // the computer's too, half a second on
        Run(m, 40);
        Assert.Equal((MeleePhase.Battle, 0), (m.Phase, m.BattleSoFar.Frames));
        Assert.InRange(asked.Count, 40 * Frame / MeleeHost.SoundSleep - 1, 53 * Frame / MeleeHost.SoundSleep);   // the pick's half second in it
        Assert.All(asked, Assert.False);
        Assert.False(m.Fighting);
        // A key that came up meanwhile isn't the first frame's.
        m.Input.BattleKeyDown(0, BattleInput.Weapon);
        Run(m, 2);
        m.Input.BattleKeyUp(0, BattleInput.Weapon);
        menu = false;
        Until(m, () => m.BattleSoFar.Frames == 1, 3);
        Assert.Equal(StatusFlags.None, m.Battle!.Sides[Bottom].Flying!.Ship.CurStatusFlags & StatusFlags.Weapon);
        // Only then: the battle's own frames ask nothing.
        Assert.True(m.Fighting);
        asked.Clear();
        Run(m, 40);
        Assert.Empty(asked);
        Assert.InRange(m.BattleSoFar.Frames, 40, 42);
        // After a later pick, as after the first; F10 pressed as it's waited for is asked after it.
        menu = true;
        Kill(m, Bottom);
        Until(m, () => m.Pick!.State == MeleePickState.Pick);
        int frames = m.BattleSoFar.Frames;
        Play(m, "fire");
        Run(m, 20);
        m.AskQuit();
        Run(m, 20);
        Assert.Equal((frames, null), (m.BattleSoFar.Frames, m.Quit));
        menu = false;
        Until(m, () => m.Quit is not null, 5);
    }

    [Fact]
    public void ItsMusicIsTheSetupsTheBattlesOnceTheFirstPicksAreMadeAndNoneOverTheGameOver()
    {
        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Human, Team("One", MeleeShip.Vux)));
        MusicScene Scene(MusicPlace place, int battle) => new(place, MusicDirector.BattleKey(battle));
        Assert.Equal(Scene(MusicPlace.MeleeSetup, 1), m.MusicScene);
        Play(m, "select");
        Until(m, () => m.Phase == MeleePhase.ToBattle);
        Assert.Equal(Scene(MusicPlace.MeleeSetupFading, 1), m.MusicScene);
        Play(m, "until:pick");
        Assert.Equal(MusicScene.Silence, m.MusicScene);
        Play(m, "fire,until:battle,none:5");
        Assert.Equal(Scene(MusicPlace.Battle, 1), m.MusicScene);
        Play(m, "f10,none:3");
        Assert.Equal(Scene(MusicPlace.Battle, 1), m.MusicScene);   // under "Really Quit?"
        Play(m, "select,none:3");
        Kill(m, Bottom);
        Until(m, () => m.Pick!.State == MeleePickState.Pick);
        Assert.Equal(Scene(MusicPlace.Battle, 1), m.MusicScene);   // and through the next pick
        Play(m, "fire,until:battle,none:5");
        Kill(m, Top);
        Until(m, () => m.Pick!.State == MeleePickState.Over);
        Assert.Equal(MusicScene.Silence, m.MusicScene);
        Play(m, "none:20,select");
        Until(m, () => m.Phase == MeleePhase.FromBattle);
        Assert.Equal(MusicScene.Silence, m.MusicScene);
        Until(m, () => m.Phase == MeleePhase.Setup);
        Assert.Equal(Scene(MusicPlace.MeleeSetup, 2), m.MusicScene);
        m.Close();
        Assert.Equal(MusicScene.Silence, m.MusicScene);
    }

    /// <summary>Everyone's one picture: the top side's ship in the enemy's place, the bottom's the one fighter, the camera theirs.</summary>
    [Fact]
    public void TheBattleShownIsOneForEveryone()
    {
        var m = InPick(Sides(MeleeControl.Standard, MeleeControl.Human));
        Assert.Null(m.Shown);
        Play(m, "right,fire,until:battle");
        int frames = 0;
        void Check()
        {
            if (m.Shown is not { } b || b.Camera.Frame == frames)
                return;
            frames = b.Camera.Frame;
            Assert.Equal((1, m.Battle!.Battle.Camera, m.Battle.Battle.StarSeed), (b.Id, b.Camera, b.StarSeed));
            Assert.Equal(m.Battle.Sides[Top].Flying!.Kind.Id(), b.Enemy.Ship);
            var me = Assert.Single(b.Fighters);
            Assert.Equal((MeleeBattleView.Viewer, "syreen", true, null), (me.PlayerId, me.Status.Ship, me.Followed, me.Armada));
            var ship = m.Battle.Sides[Bottom].Flying!.Ship;
            Assert.Equal((ship.Ship!.Current.X, ship.Ship.Current.Y, ship.CaptainsNameIndex), (me.X, me.Y, me.Status.Captain));
            Assert.Equal(m.Battle.Battle.List.Elements.Count(m.Battle.Battle.Drawn), b.Elements.Count);
        }
        m.Turned += Check;
        Run(m, 25);   // the computer's not killed its idle opponent yet
        Assert.Equal(m.BattleSoFar.Frames, frames);
        Assert.True(frames > 20);
        m.Turned -= Check;
        // Its wreck stands there while the next is picked, and its last, gone, once the battle's over.
        void Lost()
        {
            Kill(m, Top);
            var bottom = m.Battle!.Sides[Bottom].Flying!.Ship.RaceDesc!;
            Until(m, () =>
            {
                bottom.CrewLevel = bottom.MaxCrew;   // it survives
                return m.Battle.Picking.Contains(Top) || m.Pick!.State == MeleePickState.Over;
            });
        }
        var fought = m.Battle!.Sides[Top].Flying!;
        Lost();
        Assert.Equal((fought.Kind.Id(), (int)fought.Ship.CaptainsNameIndex, false), (m.Shown!.Enemy.Ship, m.Shown.Enemy.Captain, m.Shown.Enemy.Gone));
        Until(m, () => m.Battle.Picking.Count == 0 && m.Shown.Enemy.Ship != fought.Kind.Id());
        var next = m.Battle.Sides[Top].Flying!;
        Assert.NotEqual(fought, next);
        Assert.Equal((next.Kind.Id(), false), (m.Shown.Enemy.Ship, m.Shown.Enemy.Gone));
        Lost();
        Assert.Equal((MeleePickState.Over, next.Kind.Id(), true), (m.Pick!.State, m.Shown.Enemy.Ship, m.Shown.Enemy.Gone));
        Assert.NotNull(m.Shown);
        Play(m, "none:3,select");
        Until(m, () => m.Phase == MeleePhase.FromBattle);
        Assert.Null(m.Shown);
        Play(m, "until:setup,none:2,select,until:pick,fire,until:battle,none:3");
        Assert.Equal(2, m.Shown!.Id);
    }

    [Fact]
    public void AScriptAfreshStartsOverWhateverTheLastDid()
    {
        var script = MeleeScript.Parse("down,none:3");
        var m = Host(Sides(MeleeControl.Standard, MeleeControl.Human));
        Until(m, () => script.Done, script: script);
        var again = script.Afresh();
        Assert.Equal((true, false), (script.Done, again.Done));
        var option = m.Setup.Option;
        Until(m, () => again.Done, script: again);
        Assert.NotEqual(option, m.Setup.Option);
    }
}
