// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;
using Crateris.Core.World;

namespace Crateris.Presentation;

/// <summary>What an edge marker points at (stage 3c item 5; the stage 3c plan's question 12).</summary>
public enum MarkerKind
{
    /// <summary>Another player's ship.</summary>
    Player,

    /// <summary>A wreck (a player's ship destroyed in a battle that's over).</summary>
    Wreck,

    /// <summary>A leaver's container.</summary>
    Container,

    /// <summary>A battle's marker (the star map's others, stage 6b item 7; the views draw their own markers for battles).</summary>
    Battle,
}

/// <summary>
/// A target in the viewer's view: what it is, its words (its name, the
/// world or star the way to it goes by, and its distance in hyperspace's
/// coordinates where it's in another place), and where it is in the
/// view's display (the space window's pixels, as <see cref="HyperScreen"/>
/// and <see cref="IpGeometry"/> give them: far outside it for one far
/// away, and for one reached another way, a point in the way's direction).
/// <see cref="Drawn"/>: the view already draws it there.
/// </summary>
public sealed record MarkerTarget(MarkerKind Kind, string Label, double X, double Y, bool Drawn);

/// <summary>
/// A marker as drawn: its words, where (on the screen's edge, or at the
/// target on the screen), and the way it points (a unit vector; 0, 0 for a
/// label on the screen, which points at nothing).
/// </summary>
public sealed record EdgeMarker(MarkerKind Kind, string Label, double X, double Y, double DirX, double DirY)
{
    /// <summary>Whether it's an arrow on the screen's edge (the target off the screen).</summary>
    public bool AtEdge => DirX != 0 || DirY != 0;
}

/// <summary>
/// The markers to other players, wrecks and containers (stage 3c item 5;
/// the owner's answer to the stage 3c plan's question 12): in the
/// hyperspace and system views, each one not drawn on the screen gets a
/// labelled arrow at the screen's edge pointing to it, or, on the screen
/// but not drawn there (a ship in a talk or docked, one in a system whose
/// star is on the screen), its label where it is. Every player is a
/// target whatever they're doing, at their ship's place, as the status
/// panel lists them. A target in another space or view is pointed at by
/// the way to it: from hyperspace, its system's star; from a system's
/// outer view, a target in a planet's inner view by its planet, and from
/// a planet's inner view, any target outside it by the direction it lies
/// in from the planet; from a system, a target outside it by the direction
/// it lies in in hyperspace, the way out. In and to QuasiSpace (stage 3c
/// item 9) by the way there: an open portal, a vortex out
/// (<see cref="InHyperspace"/>).
/// </summary>
public static class EdgeMarkers
{
    // A point in a direction from the screen's middle, far beyond its edge.
    private const double Far = 1 << 20;

    /// <summary>
    /// A marker's colour by what it points at: another player light green,
    /// a wreck grey, a container orange, a battle red. The views' markers
    /// and the star map's others are drawn in it (<c>SisScreen.MarkerColor</c>,
    /// a wreck's a little see-through there), and so are the radar's blips
    /// of them (stage 6b item 8, <see cref="Radar"/>).
    /// </summary>
    public static Rgb ColorOf(MarkerKind kind) => kind switch
    {
        MarkerKind.Wreck => new Rgb(140, 140, 140),
        MarkerKind.Container => new Rgb(255, 153, 51),
        MarkerKind.Battle => new Rgb(255, 64, 51),
        _ => new Rgb(144, 238, 144),
    };

    private static readonly double HyperScale = (double)(1 << HyperScreen.ZoomShift) / (HyperScreen.Reduction << Units.OneShift);

    /// <summary>
    /// The targets for a viewer in hyperspace at (<paramref name="logX"/>,
    /// <paramref name="logY"/>), logical units (the screen's place), or in
    /// QuasiSpace there (<paramref name="quasi"/>, stage 3c item 9, the
    /// question 12's markers in and to QuasiSpace). A target in the other
    /// space is pointed at by the way to it: from hyperspace, a target in
    /// QuasiSpace by the nearest open way in (the Arilou's portal, a
    /// spawner's), none while none is open (the status panel gives its
    /// place); from QuasiSpace, a target in hyperspace (or a system there)
    /// by the vortex whose exit lies nearest it, or QuasiSpace's portal home
    /// while it's open if its exit, the Arilou's portal, is nearer.
    /// <paramref name="arilouCounter"/> is ARILOU_SPACE_COUNTER (the
    /// Arilou's portal open while it's up).
    /// </summary>
    /// <param name="cluster">A star's name in words.</param>
    public static List<MarkerTarget> InHyperspace(WorldSnapshot snapshot, string me, int logX, int logY, StarMap map,
        Func<Star, string> cluster, bool quasi = false, int arilouCounter = 0)
    {
        var list = new List<MarkerTarget>();
        int ux = Units.LogXToUniverse(logX), uy = Units.LogYToUniverse(logY);
        var portals = Portals.Open(snapshot, quasiSpace: false, arilouCounter);
        foreach (var s in snapshot.Ships)
        {
            if (s.Id == me)
                continue;
            var (kind, name) = Named(s);
            if (s.SystemStar is null && s.InQuasiSpace == quasi)
            {
                // In the viewer's own space: where it is.
                var (x, y) = Toward(s.LogX + s.ViewX - HyperFlight.CenterX, s.LogY + s.ViewY - HyperFlight.CenterY, logX, logY);
                bool drawn = DrawnInHyperspace(s) && StarContact.InReach(s.UniverseX, s.UniverseY, ux, uy);
                list.Add(new(kind, $"{name} {Distance(ux, uy, s.UniverseX, s.UniverseY)}", x, y, drawn));
            }
            else if (Across(kind, name, s.SystemStar, s.UniverseX, s.UniverseY, s.InQuasiSpace) is { } across)
                list.Add(across);
        }
        foreach (var c in snapshot.Containers ?? Array.Empty<ContainerSnapshot>())
        {
            string name = ContainerName(c);
            short cx = Units.LogXToUniverse(c.X), cy = Units.LogYToUniverse(c.Y);
            if (c.Star is null && c.Quasi == quasi)
            {
                var (x, y) = Toward(c.X, c.Y, logX, logY);
                list.Add(new(MarkerKind.Container, $"{name} {Distance(ux, uy, cx, cy)}", x, y, StarContact.InReach(cx, cy, ux, uy)));
            }
            else if (Across(MarkerKind.Container, name, c.Star, cx, cy, c.Quasi) is { } across)
                list.Add(across);
        }
        return list;

        // A target not in the viewer's space (or in a system): from hyperspace, its system's star, or for one in
        // QuasiSpace the nearest open portal; from QuasiSpace, the way out whose exit lies nearest it.
        MarkerTarget? Across(MarkerKind kind, string name, int? star, int tux, int tuy, bool inQuasi)
        {
            if (!quasi)
            {
                if (star is int at)
                {
                    var st = map.Stars[at];
                    var (x, y) = TowardStar(st, logX, logY);
                    return new(kind, $"{name}: {cluster(st)} {Distance(ux, uy, st.X, st.Y)}", x, y, false);
                }
                if (portals.Count == 0)
                    return null;
                var p = portals.MinBy(p => Dist2(ux, uy, p.X, p.Y));
                var (px, py) = TowardPlace(p.X, p.Y, logX, logY);
                return new(kind, $"{name}: QuasiSpace, by the portal {Distance(ux, uy, p.X, p.Y)}", px, py, false);
            }
            // From QuasiSpace: where it lies in hyperspace (a system's star's place).
            if (star is int s)
                (tux, tuy) = (map.Stars[s].X, map.Stars[s].Y);
            var ways = map.QuasiExits.Select((e, i) => (Way: map.QuasiSpace.Stars[i], e.X, e.Y, Portal: false)).ToList();
            if (arilouCounter > 0)
                ways.Add((new Star(-1, StarMap.QuasiPortalX, StarMap.QuasiPortalY, StarSize.Dwarf, StarColor.Green, null),
                    StarMap.ArilouPortalX, StarMap.ArilouPortalY, true));
            if (ways.Count == 0)
                return null;
            var best = ways.MinBy(w => Dist2(tux, tuy, w.X, w.Y));
            var (wx, wy) = TowardPlace(best.Way.X, best.Way.Y, logX, logY);
            string where = star is int named ? cluster(map.Stars[named]) : "hyperspace";
            return new(kind, $"{name}: {where}, by {(best.Portal ? "the portal" : "a vortex")} {Distance(ux, uy, best.Way.X, best.Way.Y)}",
                wx, wy, false);
        }
    }

    /// <summary>
    /// The targets for a viewer in <paramref name="system"/>, in its outer
    /// view at <paramref name="zoomRadius"/> (<paramref name="innerPlanet"/>
    /// null) or a planet's inner view. A target in QuasiSpace (stage 3c item
    /// 9) is pointed at by the way out toward the open portal nearest the
    /// system, none while none is open (<paramref name="arilouCounter"/>:
    /// ARILOU_SPACE_COUNTER).
    /// </summary>
    /// <param name="planetName">A planet's name in words (by its number in the system).</param>
    public static List<MarkerTarget> InSystem(WorldSnapshot snapshot, string me, SolarSystem system, int? innerPlanet,
        int zoomRadius, StarMap map, Func<Star, string> cluster, Func<int, string> planetName, int arilouCounter = 0)
    {
        var list = new List<MarkerTarget>();
        int radius = innerPlanet is null ? zoomRadius : IpGeometry.MaxZoomRadius;
        if (radius <= 0)
            return list;   // no zoom to place them by: a bad snapshot's (audit finding F59)
        int star = system.Star.Number;
        foreach (var s in snapshot.Ships)
        {
            if (s.Id == me)
                continue;
            var (kind, name) = Named(s);
            if (s.SystemStar == star)
                list.Add(Here(kind, name, s.InnerPlanet, s.IpX, s.IpY,
                    // In orbit or landed it's drawn at its world in the inner view as in the outer (the view's orbit
                    // markers): no label of its own there either (audit finding F48).
                    drawnInView: s.Entry is null && s.Activity is Activity.OuterSystem or Activity.InnerSystem or Activity.Battle
                        || s.Activity is Activity.Orbit or Activity.Planetside,
                    drawnAtWorld: innerPlanet is null && s.Activity is Activity.Orbit or Activity.Planetside));
            else if (s.InQuasiSpace)
            {
                if (ToQuasi(kind, name) is { } t)
                    list.Add(t);
            }
            else
                list.Add(Out(kind, name, s.SystemStar, s.UniverseX, s.UniverseY));
        }
        foreach (var c in snapshot.Containers ?? Array.Empty<ContainerSnapshot>())
        {
            string name = ContainerName(c);
            if (c.Star == star)
                list.Add(Here(MarkerKind.Container, name, c.InnerPlanet, c.X, c.Y, drawnInView: true, drawnAtWorld: false));
            else if (c.Star is int other)
                list.Add(Out(MarkerKind.Container, name, other, 0, 0));
            else if (c.Quasi)
            {
                if (ToQuasi(MarkerKind.Container, name) is { } t)
                    list.Add(t);
            }
            else
                list.Add(Out(MarkerKind.Container, name, null, Units.LogXToUniverse(c.X), Units.LogYToUniverse(c.Y)));
        }
        return list;

        // A target in QuasiSpace (stage 3c item 9): the way out to hyperspace toward the open portal nearest the
        // system's star; none while none is open.
        MarkerTarget? ToQuasi(MarkerKind kind, string name)
        {
            var portals = Portals.Open(snapshot, quasiSpace: false, arilouCounter);
            if (portals.Count == 0)
                return null;
            var p = portals.MinBy(p => Dist2(system.Star.X, system.Star.Y, p.X, p.Y));
            var (dx, dy) = Way(Units.UniverseToLogX(p.X) - (long)Units.UniverseToLogX(system.Star.X),
                Units.UniverseToLogY(p.Y) - (long)Units.UniverseToLogY(system.Star.Y));
            return new(kind, $"{name}: QuasiSpace, by the portal {Distance(system.Star.X, system.Star.Y, p.X, p.Y)}", dx, dy, false);
        }

        // A target in this system: in this view where it is (drawn by the view if it's flying there, or a
        // container); from the outer view, in a planet's inner view by its planet; from an inner view, any
        // other place in the system by the way it lies from this planet.
        MarkerTarget Here(MarkerKind kind, string name, int? planet, int ipX, int ipY, bool drawnInView, bool drawnAtWorld)
        {
            if (planet == innerPlanet)
            {
                var at = IpGeometry.LocationToDisplay(new IpPoint((short)ipX, (short)ipY), radius);
                return new(kind, name, at.X, at.Y, drawnInView);
            }
            if (innerPlanet is null)
            {
                var p = SystemLayout.OuterPlanet(system.Planets[planet!.Value], zoomRadius);
                return new(kind, $"{name}: {planetName(planet.Value)}", p.X, p.Y, drawnAtWorld);
            }
            var from = system.Planets[innerPlanet.Value];
            var (tx, ty) = planet is int q ? (system.Planets[q].X, system.Planets[q].Y) : ((short)ipX, (short)ipY);
            var (dx, dy) = Way(tx - from.X, ty - from.Y);
            return new(kind, planet is int named ? $"{name}: {planetName(named)}" : name, dx, dy, false);
        }

        // A target outside this system: by the way it lies in hyperspace, the way out.
        MarkerTarget Out(MarkerKind kind, string name, int? at, int tux, int tuy)
        {
            if (at is int other)
                (tux, tuy) = (map.Stars[other].X, map.Stars[other].Y);
            var (dx, dy) = Way(Units.UniverseToLogX((short)tux) - (long)Units.UniverseToLogX(system.Star.X),
                Units.UniverseToLogY((short)tuy) - (long)Units.UniverseToLogY(system.Star.Y));
            string where = at is int o ? $": {cluster(map.Stars[o])}" : ": hyperspace";
            return new(kind, $"{name}{where} {Distance(system.Star.X, system.Star.Y, tux, tuy)}", dx, dy, false);
        }
    }

    /// <summary>
    /// A target's marker on a screen of <paramref name="width"/> by
    /// <paramref name="height"/> (the display's pixels), its arrows kept
    /// <paramref name="margin"/> inside the edge: none for one the view
    /// draws on the screen; a label where it is for one on the screen the
    /// view doesn't draw; else an arrow on the edge, where the line from the
    /// screen's middle to it leaves the screen, pointing that way.
    /// </summary>
    public static EdgeMarker? Place(MarkerTarget t, double width, double height, double margin)
    {
        bool onScreen = t.X >= 0 && t.X < width && t.Y >= 0 && t.Y < height;
        if (onScreen)
            return t.Drawn ? null : new EdgeMarker(t.Kind, t.Label, t.X, t.Y, 0, 0);
        double cx = width / 2, cy = height / 2, dx = t.X - cx, dy = t.Y - cy;
        double len = Math.Sqrt(dx * dx + dy * dy);
        if (len == 0)
            return null;
        double ux = dx / len, uy = dy / len;
        double hx = cx - margin, hy = cy - margin;
        double s = Math.Min(ux == 0 ? double.MaxValue : hx / Math.Abs(ux), uy == 0 ? double.MaxValue : hy / Math.Abs(uy));
        return new EdgeMarker(t.Kind, t.Label, cx + ux * s, cy + uy * s, ux, uy);
    }

    private static (MarkerKind, string) Named(ShipSnapshot s) =>
        s.Wrecked ? (MarkerKind.Wreck, $"{s.Name} (wreck)") : (MarkerKind.Player, s.Name);

    /// <summary>A container's words.</summary>
    public static string ContainerName(ContainerSnapshot c) => StarMapTargets.ContainerName(c);

    // Ships the hyperspace (or QuasiSpace) view draws: flying there, or in a battle there.
    private static bool DrawnInHyperspace(ShipSnapshot s) =>
        s.Activity == Activity.Hyperspace || s.Activity == Activity.Battle && s.SystemStar is null;

    private static long Dist2(int ax, int ay, int bx, int by) => (long)(bx - ax) * (bx - ax) + (long)(by - ay) * (by - ay);

    // A universe place on the hyperspace screen (AllocHyperElement's, as a star's), in doubles and unwrapped.
    private static (double X, double Y) TowardPlace(short x, short y, int viewerLogX, int viewerLogY) =>
        ((Units.UniverseToLogX(x) + (Units.LogSpaceWidth >> 1) - (long)viewerLogX - HyperScreen.OriginX) * HyperScale,
         (Units.UniverseToLogY(y) + (Units.LogSpaceHeight >> 1) - (long)viewerLogY - HyperScreen.OriginY) * HyperScale);

    // A sprite's place on the hyperspace screen, as HyperScreen.Sprite gives it, but in doubles (far ones don't overflow).
    private static (double X, double Y) Toward(long x, long y, int viewerLogX, int viewerLogY) =>
        ((x - viewerLogX + HyperFlight.CenterX - HyperScreen.OriginX) * HyperScale,
         (y - viewerLogY + HyperFlight.CenterY - HyperScreen.OriginY) * HyperScale);

    // A star's place on the hyperspace screen, as HyperScreen.Star gives it (the view's middle its), but in doubles and unwrapped.
    private static (double X, double Y) TowardStar(Star star, int viewerLogX, int viewerLogY) =>
        ((Units.UniverseToLogX(star.X) + (Units.LogSpaceWidth >> 1) - (long)viewerLogX - HyperScreen.OriginX) * HyperScale,
         (Units.UniverseToLogY(star.Y) + (Units.LogSpaceHeight >> 1) - (long)viewerLogY - HyperScreen.OriginY) * HyperScale);

    // A point far from the screen's middle in a direction (the system views' display: y down, as the locations').
    private static (double X, double Y) Way(double dx, double dy)
    {
        double len = Math.Sqrt(dx * dx + dy * dy);
        double cx = IpGeometry.ScreenWidth / 2.0, cy = IpGeometry.ScreenHeight / 2.0;
        return len == 0 ? (cx + Far, cy) : (cx + dx / len * Far, cy + dy / len * Far);
    }

    // A distance in hyperspace's coordinates (universe units / 10, as the status panel's places), between two universe places.
    private static string Distance(int ax, int ay, int bx, int by)
    {
        double dx = bx - ax, dy = by - ay;
        return (Math.Sqrt(dx * dx + dy * dy) / 10).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
