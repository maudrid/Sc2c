// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/planets/pl_stuff.c:
// ZoomInPlanetSphere), Copyright Paul Reiche, Fred Ford and Toys for Bob,
// Inc. 1992-2002, and the UQM contributors, under the GNU GPL 2 or later.

using System;
using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>
/// The planet coming in as a ship enters orbit (ZoomInPlanetSphere): from
/// beyond a corner of the scan screen, small, to its place at its full
/// size, slowing as it comes, 24 pictures a second.
/// </summary>
public static class PlanetZoom
{
    /// <summary>ZOOM_RATE: the pictures a second.</summary>
    public const int Rate = 24;

    /// <summary>ZOOM_TIME / (ONE_SECOND / ZOOM_RATE): the pictures before the last, which has the planet in its place.</summary>
    public const int Frames = 28;

    /// <summary>SCAN_SCREEN_HEIGHT: the space above the scan map, which the planet is drawn in.</summary>
    public const int ScreenHeight = IpGeometry.ScreenHeight - SurfaceMap.Height - 5;

    /// <summary>
    /// The planet <paramref name="seconds"/> after it began to come in from
    /// a corner (<paramref name="dx"/> and <paramref name="dy"/>, 1 or -1
    /// each: right or left, below or above): its size, of its full one, and
    /// where its middle is; null once it's in its place.
    /// </summary>
    public static (double Scale, int X, int Y)? At(double seconds, int dx, int dy)
    {
        int i = (int)(Math.Max(0, seconds) * Rate);
        if (i >= Frames)
            return null;
        double scale = 1.134 - Math.Exp(-2.0 * i / Frames);
        return (scale,
            PlanetSphere.CenterX + (int)(dx * (1.0 - scale) * (IpGeometry.ScreenWidth * 6 / 10) + 0.5),
            PlanetSphere.CenterY + (int)(dy * (1.0 - scale) * (ScreenHeight * 6 / 10) + 0.5));
    }
}
