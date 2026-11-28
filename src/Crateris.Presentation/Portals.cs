// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/hyper.c: SeedUniverse's
// portals), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
// 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Data;
using Crateris.Core.World;

namespace Crateris.Presentation;

/// <summary>
/// The portals into and out of QuasiSpace as a client sees them (stage 3c
/// item 9), from a snapshot: each spawner's in hyperspace (its user's
/// ship's <see cref="ShipSnapshot.PortalCounter"/> and place), and the
/// Arilou's while ARILOU_SPACE_COUNTER is up (in hyperspace at
/// ARILOU_SPACE_X, Y, in QuasiSpace at its own place), each with its frame
/// of its space's stars' sheet as SeedUniverse draws it.
/// </summary>
public static class Portals
{
    /// <summary>A portal open: its place (universe units of its space), its frame, and whose spawner's it is (null for the Arilou's).</summary>
    public readonly record struct Shown(short X, short Y, int Frame, string? Owner);

    /// <summary>The portals open in a space.</summary>
    public static List<Shown> Open(WorldSnapshot? snapshot, bool quasiSpace, int arilouCounter)
    {
        var list = new List<Shown>();
        if (!quasiSpace && snapshot is not null)
            foreach (var s in snapshot.Ships)
                if (s.PortalCounter > 0)
                    list.Add(new((short)s.PortalX, (short)s.PortalY,
                        ((s.PortalCounter - 1) >> 1) + PortalElementFrames.HyperspaceFirst, s.Id));
        if (arilouCounter > 0)
            list.Add(quasiSpace
                ? new(StarMap.QuasiPortalX, StarMap.QuasiPortalY, arilouCounter >> 1, null)
                : new(StarMap.ArilouPortalX, StarMap.ArilouPortalY, (arilouCounter >> 1) + PortalElementFrames.HyperspaceFirst, null));
        return list;
    }
}

/// <summary>The portals' frames: in hyperspace they follow the 18 stars' of graphics.hyperstars (SeedUniverse's SD.Index + 18).</summary>
public static class PortalElementFrames
{
    public const int HyperspaceFirst = 18;
}
