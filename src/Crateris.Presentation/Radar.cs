// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/hyper.c SeedUniverse's
// drawing, DrawHyperGrid, ProcessEncounters' blips, LoadHyperspace's radar
// ground; src/uqm/hyper.h and units.h's radar constants), Copyright Paul
// Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM
// contributors.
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

/// <summary>One of the others on a player's radar (co-op rule 13): what it is and its universe place.</summary>
public readonly record struct RadarBlip(MarkerKind Kind, short X, short Y);

/// <summary>
/// What one player's radar shows (stage 6b item 8): their ship's universe
/// place (the radar's middle); whether it's QuasiSpace's (ARILOU_SPACE_SIDE
/// 2 or more: QuasiSpace's stars, the Arilou's homeworld a super giant);
/// the portals open in that space, in <see cref="Portals.Open"/>'s order
/// (a spawner's, then the Arilou's: SeedUniverse's SD array); the
/// encounters' universe places (loc_pt), in encounter_q's order; and the
/// others (co-op rule 13).
/// </summary>
public sealed record RadarScene((short X, short Y) Ship, bool QuasiSpace, IReadOnlyList<(short X, short Y)> Portals,
    IReadOnlyList<(short X, short Y)> Encounters, IReadOnlyList<RadarBlip> Others);

/// <summary>
/// The radar drawn as UQM draws it (stage 6b item 8; SeedUniverse, every
/// hyperspace frame), through <see cref="UqmCanvas"/> in its box
/// (<see cref="UqmCanvas.Radar"/>, RadarContext: 56 by 53 at 260, 184): about
/// ±378 by ±300 universe units round the ship, on a green ground with a
/// grid every 200 units (DrawHyperGrid); the stars within XOFFS and YOFFS
/// of the ship as blips by size (graphics.ambient's frames 92 to 94); the
/// portals open there (95); every encounter (91), off the screen too; the
/// ship's own blip in the middle (90); and a bevelled border.
/// <para>
/// The others (co-op rule 13: the other players, wrecks, containers and
/// battles, as the star map has them, <see cref="StarMapTargets"/>) are
/// drawn after the encounters and before the ship's blip, each a filled
/// stamp in its edge marker's colour (<see cref="EdgeMarkers.ColorOf"/>): a
/// player or a wreck the ship's blip (frame 90, four corners round an empty
/// middle), a container or a battle an encounter's (91, a 3 by 3 square),
/// which fills the middle of a ship's blip at the same place (a player in
/// a battle). Only those within XOFFS and YOFFS, as UQM keeps encounters.
/// </para>
/// </summary>
public sealed class Radar
{
    /// <summary>stars_in_space in hyperspace: the radar's blips.</summary>
    public const string Sheet = "graphics.ambient";

    /// <summary>SeedUniverse's blip_frame (the ship), ProcessEncounters' (an encounter), the stars' first (blip_frame + 2 + STAR_TYPE), a portal's.</summary>
    public const int ShipFrame = 90, EncounterFrame = 91, StarFrame = 92, PortalFrame = 95;

    private const int W = UqmCanvas.RadarWidth, H = UqmCanvas.RadarHeight;
    private const int UnitScreenWidth = 63, UnitScreenHeight = 50, RadarScreens = 12;
    private const int ScanWidth = UnitScreenWidth * RadarScreens, ScanHeight = UnitScreenHeight * RadarScreens;

    /// <summary>hyper.c's XOFFS and YOFFS: how far from the ship stars, portals and encounters are drawn (universe units).</summary>
    public const int SpanX = (ScanWidth + (UnitScreenWidth << 2)) >> 1, SpanY = (ScanHeight + (UnitScreenHeight << 2)) >> 1;

    private const int GridOffset = 200;
    private const int MaxX = Units.MaxXUniverse, MaxY = Units.MaxYUniverse;

    /// <summary>ARILOU_HOME_X, ARILOU_HOME_Y (hyper.h): the Arilou's homeworld, a super giant on QuasiSpace's radar.</summary>
    private const short ArilouHomeX = StarMap.QuasiPortalX + (ScanWidth >> 1) * 3, ArilouHomeY = StarMap.QuasiPortalY + (ScanHeight >> 1) * 3;

    private static readonly Rgb Ground = Rgb.From15(0x00, 0x0E, 0x00), GridColor = Rgb.From15(0x00, 0x10, 0x00),
        Light = Rgb.From15(0x0E, 0x0E, 0x0E), Dark = Rgb.From15(0x06, 0x06, 0x06), Corner = Rgb.From15(0x08, 0x08, 0x08);

    private readonly StarMap _stars;

    /// <param name="stars">The stars (hyperspace's, with QuasiSpace's).</param>
    public Radar(StarMap stars) => _stars = stars;

    /// <summary>SeedUniverse's drawing of the radar, in RadarContext, its ground set as LoadHyperspace sets it.</summary>
    public void Draw(UqmCanvas c, RadarScene scene)
    {
        var old = c.SetContext(c.Radar);
        c.SetBackground(Ground);
        var (ux, uy) = scene.Ship;
        short ox = (short)(X(ux) - (W >> 1)), oy = (short)(Y(uy) - (H >> 1));
        Grid(c, ux, uy, ox, oy);

        var stars = _stars.Of(scene.QuasiSpace).Stars;
        for (int i = StarMapScreen.FindStar(stars, -1, scene.Ship, SpanX, SpanY); i >= 0;
             i = StarMapScreen.FindStar(stars, i, scene.Ship, SpanX, SpanY))
        {
            var star = stars[i];
            int type = (int)star.Size;
            if (scene.QuasiSpace && star.X == ArilouHomeX && star.Y == ArilouHomeY)
                type = (int)StarSize.SuperGiant;
            c.Stamp(Sheet, StarFrame + type, (short)(X(star.X) - ox), (short)(Y(star.Y) - oy));
        }

        // The portals, the last first (SeedUniverse's do { --i; ... } while (i)), each within its span.
        for (int i = scene.Portals.Count - 1; i >= 0; --i)
        {
            var (px, py) = scene.Portals[i];
            int sx = px - ux + SpanX, sy = py - uy + SpanY;
            if (sx < 0 || sy < 0 || sx >= SpanX << 1 || sy >= SpanY << 1)
                continue;
            c.Stamp(Sheet, PortalFrame, (short)(X(px) - ox), (short)(Y(py) - oy));
        }

        foreach (var (ex, ey) in scene.Encounters)
            c.Stamp(Sheet, EncounterFrame, (short)(X(ex) - ox), (short)(Y(ey) - oy));

        // The others (co-op rule 13), in their edge markers' colours.
        foreach (var b in scene.Others)
        {
            if (Math.Abs(b.X - ux) > SpanX || Math.Abs(b.Y - uy) > SpanY)
                continue;
            c.SetForeground(EdgeMarkers.ColorOf(b.Kind));
            c.FilledStamp(Sheet, b.Kind is MarkerKind.Player or MarkerKind.Wreck ? ShipFrame : EncounterFrame,
                (short)(X(b.X) - ox), (short)(Y(b.Y) - oy));
        }

        c.Stamp(Sheet, ShipFrame, W >> 1, H >> 1);

        // The border: light above and left, dark below and right, the two other corners between.
        c.SetForeground(Light);
        c.FillRect(new URect(0, 0, W - 1, 1));
        c.FillRect(new URect(0, 0, 1, H - 1));
        c.SetForeground(Dark);
        c.FillRect(new URect(W - 1, 1, 1, H - 1));
        c.FillRect(new URect(1, H - 1, W - 2, 1));
        c.SetForeground(Corner);
        c.Point(0, H - 1);
        c.Point(W - 1, 0);
        c.SetContext(old);
    }

    // A universe place on the radar's scale (before the origin's taken off), as COORD.
    private static short X(int x) => (short)((long)x * W / ScanWidth);

    private static short Y(int y) => (short)((long)(MaxY - y) * H / ScanHeight);

    // DrawHyperGrid: the ground, then a line every GridOffset universe units across the span (from 0, to the universe's end).
    private static void Grid(UqmCanvas c, short ux, short uy, short ox, short oy)
    {
        c.Clear();
        c.SetForeground(GridColor);
        int sx = ux - (ScanWidth >> 1);
        if (sx < 0)
            sx = 0;
        else
            sx -= sx % GridOffset;
        int ex = ux + (ScanWidth >> 1);
        if (ex > MaxX + 1)
            ex = MaxX + 1;
        int sy = uy - (ScanHeight >> 1);
        if (sy < 0)
            sy = 0;
        else
            sy -= sy % GridOffset;
        int ey = uy + (ScanHeight >> 1);
        if (ey > MaxY + 1)
            ey = MaxY + 1;

        var r = new URect(0, (short)(Y(ey) - oy), 1, 0);
        r.H = (short)((short)(Y(sy) - oy) - r.Y + 1);
        for (int x = sx; x <= ex; x += GridOffset)
        {
            r.X = (short)(X(x) - ox);
            c.FillRect(r);
        }
        r.X = (short)(X(sx) - ox);
        r.W = (short)((short)(X(ex) - ox) - r.X + 1);
        r.H = 1;
        for (int y = sy; y <= ey; y += GridOffset)
        {
            r.Y = (short)(Y(y) - oy);
            c.FillRect(r);
        }
    }

    /// <summary>
    /// A player's radar from the snapshot they were sent: their ship at the
    /// screen's place (<paramref name="logX"/>, <paramref name="logY"/>, the
    /// hyperspace view's: the ship's, or while its entry into a star plays,
    /// where it touched the star) in its space (<paramref name="quasiSpace"/>);
    /// the portals open there (<see cref="Portals.Open"/>, with
    /// <paramref name="arilouCounter"/>, ARILOU_SPACE_COUNTER); the
    /// encounters they see (<see cref="GroupSnapshot.SeenBy"/>: those in
    /// hyperspace within the span, hidden ones too; none in QuasiSpace); and
    /// the others in that space (<see cref="StarMapTargets.Of"/>: one in a
    /// system at its star).
    /// </summary>
    public static RadarScene SceneOf(WorldSnapshot snapshot, string me, int logX, int logY, bool quasiSpace, StarMap map,
        int arilouCounter)
    {
        var portals = Portals.Open(snapshot, quasiSpace, arilouCounter).Select(p => (p.X, p.Y)).ToList();
        var encounters = new List<(short X, short Y)>();
        if (!quasiSpace)
            foreach (var g in GroupSnapshot.SeenBy(snapshot, me))
                if (g.Star is null)
                    encounters.Add((Units.LogXToUniverse(g.X), Units.LogYToUniverse(g.Y)));
        var others = StarMapTargets.Of(snapshot, me, quasiSpace, map, _ => "").Select(t => new RadarBlip(t.Kind switch
        {
            StarMapTargetKind.Wreck => MarkerKind.Wreck,
            StarMapTargetKind.Container => MarkerKind.Container,
            StarMapTargetKind.Battle => MarkerKind.Battle,
            _ => MarkerKind.Player,
        }, t.X, t.Y)).ToList();
        return new RadarScene((Units.LogXToUniverse(logX), Units.LogYToUniverse(logY)), quasiSpace, portals, encounters, others);
    }
}
