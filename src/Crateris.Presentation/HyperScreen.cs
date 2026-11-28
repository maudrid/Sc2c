// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0: where the hyperspace view draws
// things (CalcReduction, CalcView, CalcDisplayCoord and PostProcessQueue in
// src/uqm/process.c with the default smooth zoom, AllocHyperElement and
// AddStars in src/uqm/hyper.c), Copyright Paul Reiche, Fred Ford and Toys
// for Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;
using Crateris.Core.World;

namespace Crateris.Presentation;

/// <summary>
/// Places on UQM's hyperspace screen (the 242 x 227 SIS screen): elements
/// sit in a logical space of 8192 x 7680 around the ship, and the view
/// shows them at a quarter of a pixel per logical unit. The view's corner
/// is fixed (CalcReduction always gives 1x in hyperspace), so the ship is
/// drawn at (128, 120) when the view has caught up with it, a little right
/// of and below the screen's middle.
/// </summary>
public static class HyperScreen
{
    public const int ZoomShift = 8;
    public const int MaxZoomOut = 1 << (ZoomShift + Units.MaxReduction - 1);   // 1024

    /// <summary>CalcReduction's answer in hyperspace: 1x.</summary>
    public const int Reduction = 1 << ZoomShift;

    /// <summary>SpaceOrg (CalcView): the logical point at the screen's top left corner.</summary>
    public const int OriginX = ((Units.LogSpaceWidth >> 1) - Units.LogSpaceWidth * Reduction / (MaxZoomOut << 2)) & ~((1 << Units.OneShift) - 1);
    public const int OriginY = ((Units.LogSpaceHeight >> 1) - Units.LogSpaceHeight * Reduction / (MaxZoomOut << 2)) & ~((1 << Units.OneShift) - 1);

    /// <summary>CalcDisplayCoord with the smooth zoom (C division, towards zero).</summary>
    public static int Display(int c, int origin) => ((c - origin) << ZoomShift) / (Reduction << Units.OneShift);

    /// <summary>WRAP_X and WRAP_Y: into the logical space, as UQM's COUNT.</summary>
    private static int Wrap(long v, int w) => (ushort)(v < 0 ? v + w : v >= w ? v - w : v);

    /// <summary>
    /// A ship drawn on the screen of the ship at (<paramref name="viewerLogX"/>,
    /// <paramref name="viewerLogY"/>): its own place in its view, moved by how
    /// far it is from the viewer. Only meaningful for a ship near the viewer
    /// (<see cref="StarContact.InReach(int, int, int, int)"/>); the distance isn't wrapped, as hyperspace
    /// doesn't wrap at the map's scale.
    /// </summary>
    public static (int X, int Y) Ship(int logX, int logY, int viewX, int viewY, int viewerLogX, int viewerLogY) =>
        (Display(checked((int)((long)logX - viewerLogX + viewX)), OriginX),
         Display(checked((int)((long)logY - viewerLogY + viewY)), OriginY));

    /// <summary>
    /// A sprite at a place in hyperspace's logical units (where its ship's
    /// view puts it: <see cref="StarContact.SpritePosition"/>), drawn on the
    /// screen of the ship at (<paramref name="viewerLogX"/>, <paramref name="viewerLogY"/>).
    /// </summary>
    public static (int X, int Y) Sprite(long x, long y, int viewerLogX, int viewerLogY) =>
        (Display(checked((int)(x - viewerLogX + HyperFlight.CenterX)), OriginX),
         Display(checked((int)(y - viewerLogY + HyperFlight.CenterY)), OriginY));

    /// <summary>AllocHyperElement's place for a star, drawn on the screen of the ship at (<paramref name="logX"/>, <paramref name="logY"/>).</summary>
    public static (int X, int Y) Star(Star star, int logX, int logY) => Place(star.X, star.Y, logX, logY);

    /// <summary>AllocHyperElement's place for a universe point (a star's, a portal's: stage 3c item 9), on the screen of the ship at (<paramref name="logX"/>, <paramref name="logY"/>).</summary>
    public static (int X, int Y) Place(short x, short y, int logX, int logY) =>
        (Display(Wrap(Units.UniverseToLogX(x) + (Units.LogSpaceWidth >> 1) - (long)logX, Units.LogSpaceWidth), OriginX),
         Display(Wrap(Units.UniverseToLogY(y) + (Units.LogSpaceHeight >> 1) - (long)logY, Units.LogSpaceHeight), OriginY));

    /// <summary>
    /// A group of alien ships in hyperspace as the screen of the ship at
    /// (<paramref name="viewerLogX"/>, <paramref name="viewerLogY"/>) draws
    /// it (ProcessEncounter: its element at log_x, log_y less the ship's,
    /// the view's middle added, as a star's; a stamp of its frame of
    /// graphics.hyperstars, the vortex's or the globe's, which UQM doesn't
    /// colour): its place and frame, or null when its element isn't drawn
    /// (<see cref="GroupSnapshotFlags.Hidden"/>) or it's a system's group.
    /// </summary>
    public static (int X, int Y, int Frame)? Group(GroupSnapshot g, int viewerLogX, int viewerLogY)
    {
        if (g.Star is not null || (g.Flags & GroupSnapshotFlags.Hidden) != 0)
            return null;
        var (x, y) = Sprite(g.X, g.Y, viewerLogX, viewerLogY);
        return (x, y, g.Frame);
    }
}
