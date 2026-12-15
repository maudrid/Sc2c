// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (hyper.c hyper_collision, hyper_death,
// AddStars and AllocHyperElement; process.c's collision of moving
// elements; collide.h's intersect points), Copyright Paul Reiche, Fred Ford
// and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Uqm;

namespace Crateris.Core.Hyperspace;

/// <summary>
/// When a ship in hyperspace flies into a star, as hyper_collision decides
/// it, by UQM's sprite intersection (<see cref="Intersection"/>): the
/// flagship's hyperspace frame for its facing, moving over the frame from
/// where its sprite was to where it is, against each star near enough to be
/// on its screen (AddStars). A star is tested as a single point at its
/// centre (UQM's one-pixel frame), except the star just left, which is
/// tested with its whole image (hyper_death). Elements are placed in
/// hyperspace's logical space around the ship (AllocHyperElement) and
/// tested in display pixels, a quarter of a logical unit (WORLD_TO_DISPLAY).
/// </summary>
public static class StarContact
{
    /// <summary>How near a star must be for AddStars to put it near a ship: XOFFS and YOFFS over NUM_RADAR_SCREENS, in universe units.</summary>
    public const int ReachX = ((63 * 12 + (63 << 2)) >> 1) / 12;   // 42
    public const int ReachY = ((50 * 12 + (50 << 2)) >> 1) / 12;   // 33

    /// <summary>Whether AddStars puts a star near a ship at a universe position (only those can be touched, or drawn).</summary>
    public static bool InReach(Star star, int universeX, int universeY) => InReach(star.X, star.Y, universeX, universeY);

    /// <summary>Whether a universe position is within that reach of a ship's (other ships are drawn by it too).</summary>
    public static bool InReach(int x, int y, int universeX, int universeY) =>
        Math.Abs(x - universeX) <= ReachX && Math.Abs(y - universeY) <= ReachY;

    /// <summary>
    /// Call once per hyperspace frame, after the ship has moved, with where
    /// its sprite was before the move (<see cref="SpritePosition"/>; the
    /// sprite is taken as still if not given). Returns the star the ship
    /// enters, or null. A ship only enters a star while moving or steering;
    /// a ship at rest on a star stays in hyperspace, and that star becomes
    /// the one it's on (<see cref="HyperFlight.StarJustLeft"/>, hyper_collision's
    /// CurStarDescPtr; stage 3c item 9), so it doesn't fall in as it starts
    /// to move. The star just left can't be entered until the ship has
    /// cleared its image once. A ship <paramref name="appearing"/> (its
    /// first frame as a loaded game's, UQM's APPEARING) is on a star it
    /// touches whatever it does, as one at rest (hyper_collision). A ship
    /// on its autopilot (<see cref="HyperFlight.Autopilot"/>, stage 6b
    /// item 1) enters only the star at the autopilot's point, passing over
    /// the others (hyper_collision's autopilot test), and at rest is on any
    /// it touches as before. <paramref name="map"/> is the ship's space's
    /// stars (hyperspace's or QuasiSpace's, <see cref="StarMap.Of"/>).
    /// </summary>
    public static Star? Check(HyperFlight ship, StarMap map, ContactShapes shapes, (long X, long Y)? before = null,
        bool appearing = false)
    {
        var now = SpritePosition(ship);
        var was = before ?? now;
        IntersectFrame shipFrame = shapes.HyperFlagship[ship.Facing];

        // The ship's element, in the logical space around it (its place in its
        // view is ViewX), moving from where it was to where it is.
        IntersectControl Ship() => new(shipFrame, Display(was.X - now.X + ship.ViewX), Display(was.Y - now.Y + ship.ViewY))
        {
            EndX = Display(ship.ViewX),
            EndY = Display(ship.ViewY),
        };

        bool Touches(Star s, IntersectFrame frame) => Intersection.DrawablesIntersect(Ship(),
            new IntersectControl(frame,
                Display(Units.UniverseToLogX(s.X) + (Units.LogSpaceWidth >> 1) - (long)ship.LogX),
                Display(Units.UniverseToLogY(s.Y) + (Units.LogSpaceHeight >> 1) - (long)ship.LogY)),
            Intersection.MaxTimeValue) != 0;

        // hyper_death: the star just left stays off limits only while the
        // ship still touches its image. The first frame it doesn't, the
        // star is forgotten, so StarJustLeft always means "still on it".
        if (ship.StarJustLeft is int left)
        {
            if ((uint)left >= (uint)map.Stars.Count)
                ship.StarJustLeft = null;   // not a star of this map
            else
            {
                Star s = map.Stars[left];
                // Out of AddStars' reach it isn't touched (and its place wouldn't fit the display's shorts: a far
                // star_just_left in a hand-made save, audit finding F60).
                if (!InReach(s, ship.UniverseX, ship.UniverseY)
                        || !Touches(s, shapes.Stars(ship.Quasi)[s.HyperspaceFrame]))
                    ship.StarJustLeft = null;
            }
        }

        var (dx, dy) = ship.Velocity.Current();
        bool active = !appearing && (dx != 0 || dy != 0
            || (ship.Status & (HyperFlight.StatusLeft | HyperFlight.StatusRight | HyperFlight.StatusThrust
                               | HyperFlight.StatusWeapon | HyperFlight.StatusSpecial)) != 0);

        // The stars AddStars puts near the ship; if two are touched at once
        // (none are close enough in 0.8.0's map), the nearest. A ship at
        // rest touching one doesn't go in: it's on it, as if just left
        // (hyper_collision's CurStarDescPtr), until it leaves it (stage 3c
        // item 9: as a ship spun back in on the Arilou's homeworld is). A
        // ship moving on its autopilot passes over every star but the
        // autopilot's (hyper_collision: nothing happens, CurStarDescPtr
        // unchanged).
        Star? best = null;
        long bestDist = long.MaxValue;
        int ux = ship.UniverseX, uy = ship.UniverseY;
        foreach (Star s in map.InYRange(uy - ReachY, uy + ReachY))
        {
            if (s.Number == ship.StarJustLeft || !InReach(s, ux, uy)
                    || active && ship.Autopilot is { } autopilot && (s.X, s.Y) != autopilot
                    || !Touches(s, shapes.HyperPoint))
                continue;
            long ex = Units.UniverseToLogX(s.X) - now.X, ey = Units.UniverseToLogY(s.Y) - now.Y;
            long d = ex * ex + ey * ey;
            if (d < bestDist)
            {
                best = s;
                bestDist = d;
            }
        }
        if (!active)
        {
            if (best is not null)
                ship.StarJustLeft = best.Number;
            return null;
        }
        return best;
    }

    /// <summary>
    /// Whether the ship, moving from where its sprite was
    /// (<paramref name="before"/>; still if not given) to where it is,
    /// touches an element of <paramref name="frame"/> at a universe place of
    /// its space (stage 3c item 9: a portal, AllocHyperElement's place), as
    /// <see cref="Check"/> tests a star.
    /// </summary>
    public static bool Touches(HyperFlight ship, ContactShapes shapes, IntersectFrame frame, short x, short y,
        (long X, long Y)? before = null)
    {
        var now = SpritePosition(ship);
        var was = before ?? now;
        var shipControl = new IntersectControl(shapes.HyperFlagship[ship.Facing],
            Display(was.X - now.X + ship.ViewX), Display(was.Y - now.Y + ship.ViewY))
        {
            EndX = Display(ship.ViewX),
            EndY = Display(ship.ViewY),
        };
        return Intersection.DrawablesIntersect(shipControl,
            new IntersectControl(frame,
                Display(Units.UniverseToLogX(x) + (Units.LogSpaceWidth >> 1) - (long)ship.LogX),
                Display(Units.UniverseToLogY(y) + (Units.LogSpaceHeight >> 1) - (long)ship.LogY)),
            Intersection.MaxTimeValue) != 0;
    }

    /// <summary>WORLD_TO_DISPLAY of a logical coordinate.</summary>
    private static short Display(long logical) => checked((short)(logical >> Units.OneShift));

    /// <summary>Where the ship's sprite is (<see cref="HyperFlight.SpriteAt"/>).</summary>
    public static (long X, long Y) SpritePosition(HyperFlight ship) =>
        HyperFlight.SpriteAt(ship.LogX, ship.LogY, ship.ViewX, ship.ViewY);
}
