// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from UQM (planets/lander.c: AnimateLanderWarmup, AnimateLaunch), Copyright Paul Reiche, Fred Ford
// 1992-2002, and the UQM contributors, under the GNU GPL 2 or later.

using Crateris.Core.World;

namespace Crateris.Core.Planetside;

/// <summary>What the lander's gauges show of its warm-up (<see cref="LanderFlight.WarmUpAt"/>).</summary>
/// <param name="Crew">The crew aboard so far.</param>
/// <param name="Shot">The gun drawn.</param>
/// <param name="Engine">The engine's pictures drawn: 0 to 2 (the speed upgrade's is one).</param>
/// <param name="Cargo">The cargo pod drawn (with the upgrade).</param>
public readonly record struct LanderWarmUp(int Crew, bool Shot, int Engine, bool Cargo);

/// <summary>
/// The lander's way from its ship to the planet and back, seen from orbit:
/// the warm-up in the gauges (AnimateLanderWarmup: the power, its crew
/// boarding one by one, the gun, the engine, the cargo pod, each some
/// thirtieths of a second after the last), then the launch
/// (AnimateLaunch: graphics.landerlaunch's frames over the planet, 22 a
/// second); after the take-off graphics.landerreturn's the same way. In
/// UQM's ticks, from the phase's start.
/// </summary>
public static class LanderFlight
{
    /// <summary>ANIM_FRAME_RATE (ONE_SECOND / 30): the warm-up's step.</summary>
    public const int WarmUpTick = Lander.TicksPerSecond / 30;
    /// <summary>AnimateLaunch's step (ONE_SECOND / 22).</summary>
    public const int FlightTick = Lander.TicksPerSecond / 22;
    /// <summary>The frames of graphics.landerlaunch and graphics.landerreturn.</summary>
    public const int LaunchPictures = 28, ReturnPictures = 20;

    /// <summary>The warm-up's ticks for a lander of <paramref name="crew"/> with its ship's upgrades.</summary>
    public static int WarmUpTicks(int crew, LanderUpgrades upgrades) => WarmUpTick * (2 + crew + 2 + 2
        + ((upgrades & LanderUpgrades.Speed) != 0 ? 0 : 2) + ((upgrades & LanderUpgrades.Cargo) != 0 ? 2 : 0) + 2);

    /// <summary>What the warm-up has drawn <paramref name="ticks"/> after it began.</summary>
    public static LanderWarmUp WarmUpAt(int ticks, int crew, LanderUpgrades upgrades)
    {
        int step = Math.Max(0, ticks) / WarmUpTick;   // the steps waited so far
        int aboard = Math.Clamp(step - 2, 0, crew);
        step -= 2 + crew + 2;
        bool shot = step >= 0;
        bool fast = (upgrades & LanderUpgrades.Speed) != 0;
        int engine = step < 2 ? 0 : fast || step >= 4 ? 2 : 1;
        bool cargo = (upgrades & LanderUpgrades.Cargo) != 0 && step >= (fast ? 4 : 6);
        return new LanderWarmUp(aboard, shot, engine, cargo);
    }

    /// <summary>The surface frames <paramref name="ticks"/> take, rounded up.</summary>
    internal static int SurfaceFrames(int ticks) => (ticks + Lander.FrameTicks - 1) / Lander.FrameTicks;

    /// <summary>The launch's picture <paramref name="ticks"/> after the phase began (the warm-up first), or null before and after it.</summary>
    public static int? LaunchPicture(int ticks, int crew, LanderUpgrades upgrades) =>
        Picture(ticks - WarmUpTicks(crew, upgrades), LaunchPictures);

    /// <summary>The return's picture <paramref name="ticks"/> after the phase began, or null after it.</summary>
    public static int? ReturnPicture(int ticks) => Picture(ticks, ReturnPictures);

    private static int? Picture(int ticks, int count) => ticks >= 0 && ticks / FlightTick < count ? ticks / FlightTick : null;
}
