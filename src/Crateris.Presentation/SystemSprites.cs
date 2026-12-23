// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (planets/solarsys.c: sortPlanetPositions,
// ValidateOrbit's choice of image, CalcSunSize, SetPlanetColorMap,
// DrawInnerPlanets, DrawSystem and CreateStarBackGround),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;

using Crateris.Core.World;

namespace Crateris.Presentation;

/// <summary>
/// One sprite drawn in a system view: a frame of a sheet at a place on the
/// system screen (the frame's hot spot goes there), and for worlds and the
/// sun the colour table entry it's drawn with (-1 for the others). World
/// says what it shows: in the outer view the planet's number (-1 the sun),
/// in the inner view the moon's number (-1 the planet itself), and -1 for
/// background stars.
/// </summary>
public readonly record struct SystemStamp(SystemSheet Sheet, int Frame, int X, int Y, int ColorEntry, int World = -1);

/// <summary>
/// What UQM's DrawSystem stamps in the outer and inner views, in its
/// order, and the system's star background (CreateStarBackGround).
/// </summary>
public static class SystemSprites
{
    public const int StarbaseFrame = WorldImages.StarbaseFrame;
    public const int ShieldFrame = 17;
    public const int SaMatraFrame = WorldImages.SaMatraFrame;

    /// <summary>The background: 8 dim pieces drawn 5 times each, then 8 bright ones 30 times each.</summary>
    public const int DimPieces = 8, DimDrawn = 5, BrightPieces = 8, BrightDrawn = 30;

    /// <summary>PLANCOLOR: a colour family's entry in colortable.orbplan.</summary>
    public static int ColorEntry(string bodyColor) => bodyColor switch
    {
        "BLUE_BODY" => 0,
        "GREEN_BODY" => 1,
        "ORANGE_BODY" => 2,
        "RED_BODY" => 3,
        "WHITE_BODY" or "GRAY_BODY" => 4,
        "YELLOW_BODY" => 5,
        "CYAN_BODY" => 6,
        "PURPLE_BODY" => 7,
        "VIOLET_BODY" => 8,
        _ => throw new ArgumentException($"unknown planet colour {bodyColor}"),
    };

    /// <summary>
    /// sortPlanetPositions: the sun (-1) and the planets in drawing order.
    /// UQM sorts once on entering the system, by each one's location
    /// (the sun's is 0, 0), not where it's drawn, so the order is the same
    /// at every zoom.
    /// </summary>
    public static int[] DrawOrder(SolarSystem system)
    {
        int n = system.Planets.Count;
        var order = new int[n + 1];
        for (int i = 0; i <= n; ++i)
            order[i] = i - 1;
        int Y(int i) => i < 0 ? 0 : system.Planets[i].Y;
        for (int i = 0; i <= n; ++i)
            for (int j = n; j > i; --j)
                if (Y(order[i]) > Y(order[j]))
                    (order[i], order[j]) = (order[j], order[i]);
        return order;
    }

    private static int Entry(SystemGenerator generator, WorldDesc w) =>
        ColorEntry(generator.Types[WorldTypes.PlanetType(w.DataIndex)].BodyColor);

    private static SystemStamp World(SystemGenerator generator, WorldDesc w, int size, WorldDesc lightFrom, IpPoint at, int world)
    {
        var (sheet, frame) = WorldImages.Of(w, size, lightFrom);
        return new SystemStamp(sheet, frame, at.X, at.Y, sheet == SystemSheet.Worlds ? Entry(generator, w) : -1, world);
    }

    /// <summary>DrawSystem's outer view at a zoom: the sun and planets in <see cref="DrawOrder"/>.</summary>
    public static List<SystemStamp> Outer(SolarSystem system, int zoomRadius)
    {
        var stamps = new List<SystemStamp>();
        int add = SystemLayout.OuterSizeAdd(zoomRadius);
        foreach (int i in DrawOrder(system))
        {
            if (i < 0)
                stamps.Add(new SystemStamp(SystemSheet.Sun, system.SunType + SystemLayout.SunSize(zoomRadius),
                    SystemLayout.CenterX, SystemLayout.CenterY, (int)system.Star.Color));
            else
            {
                WorldDesc pl = system.Planets[i];
                stamps.Add(World(system.Generator, pl, SystemLayout.ImageSize(system.Generator, pl.DataIndex, add), pl,
                    SystemLayout.OuterPlanet(pl, zoomRadius), i));
            }
        }
        return stamps;
    }

    /// <summary>
    /// DrawInnerPlanets: the planet in the middle (a shielded one as its
    /// shield), then its moons in order.
    /// </summary>
    public static List<SystemStamp> Inner(SolarSystem system, int planet)
    {
        var stamps = new List<SystemStamp>();
        WorldDesc pl = system.Planets[planet];
        var middle = new IpPoint(SystemLayout.CenterX, SystemLayout.CenterY);
        var s = World(system.Generator, pl, SystemLayout.ImageSize(system.Generator, pl.DataIndex, SystemLayout.InnerPlanetSizeAdd), pl, middle, -1);
        if (WorldTypes.HasPlanetData(pl.DataIndex) && WorldTypes.IsShielded(pl.DataIndex))
            s = new SystemStamp(SystemSheet.Junk, ShieldFrame, middle.X, middle.Y, -1);
        stamps.Add(s);
        WorldDesc[] moons = system.Moons(planet);
        for (int m = 0; m < moons.Length; ++m)
            stamps.Add(World(system.Generator, moons[m], SystemLayout.ImageSize(system.Generator, moons[m].DataIndex, SystemLayout.MoonSizeAdd), pl,
                SystemLayout.InnerMoon(moons[m]), m));
        return stamps;
    }

    /// <summary>
    /// CreateStarBackGround: the background stars, from the system
    /// generator's random numbers seeded with the star's seed. Each is a
    /// frame of the orbit background at a place on the system screen.
    /// </summary>
    public static List<SystemStamp> StarBackground(Star star)
    {
        var rng = new SysRandom(star.Seed);
        var stamps = new List<SystemStamp>(DimPieces * DimDrawn + BrightPieces * BrightDrawn);
        int frame = 0;
        void Pieces(int pieces, int drawn)
        {
            for (int i = 0; i < pieces; ++i, ++frame)
                for (int j = 0; j < drawn; ++j)
                {
                    uint v = rng.Random();
                    stamps.Add(new SystemStamp(SystemSheet.Junk, frame,
                        (ushort)v % IpGeometry.ScreenWidth, (ushort)(v >> 16) % IpGeometry.ScreenHeight, -1));
                }
        }
        Pieces(DimPieces, DimDrawn);
        Pieces(BrightPieces, BrightDrawn);
        return stamps;
    }

    /// <summary>spawn_ip_group: a system's group is drawn as its race's ship's melee icon, this frame (the drone's sheet has one: SetAbsFrameIndex wraps).</summary>
    public const int GroupIconFrame = 1;

    /// <summary>The sheets groups are drawn from: every ship's melee icon, the Ur-Quan drone's too, which no battle has.</summary>
    public static IEnumerable<string> GroupSheets(ShipDescriptions ships) =>
        ships.All.Select(s => s.Graphics.MeleeIcon).OfType<string>().Distinct();

    /// <summary>
    /// A system's group as the screen of a ship in view <paramref name="view"/>
    /// (0 the outer system, else 1 + the planet whose inner system) at its
    /// zoom (<paramref name="zoomRadius"/>, the outer system's) draws it
    /// (ip_group_preprocess: locationToDisplay of its loc at the view's
    /// zoom, an inner system's always MAX_ZOOM_RADIUS; not drawn in another
    /// view, nor on the frames a re-forming group flashes off,
    /// <see cref="GroupSnapshotFlags.Hidden"/>): its place on the screen,
    /// or null.
    /// </summary>
    public static IpPoint? Group(GroupSnapshot g, int view, int zoomRadius)
    {
        if (g.Star is null || g.View != view || (g.Flags & GroupSnapshotFlags.Hidden) != 0 || view == 0 && zoomRadius <= 0)
            return null;   // (no zoom: a bad snapshot's, audit finding F59)
        return IpGeometry.LocationToDisplay(new IpPoint((short)g.X, (short)g.Y), view == 0 ? zoomRadius : IpGeometry.MaxZoomRadius);
    }
}

/// <summary>
/// The system view's stamps, made once a view (an outer view by star and
/// zoom, an inner one by star and planet) and the systems' story: the
/// story changes a system's worlds (stage 3c item 11: the Chmmr's world
/// loses its shield once they're free, Spathiwa gains one), so a view seen
/// before the change is made again after it (audit finding F12).
/// </summary>
public sealed class SystemStampCache
{
    private readonly Dictionary<(SystemStoryState Story, int Star, int Planet, int Zoom), (List<SystemStamp> Stamps, WorldDesc[] Moons)> _views = new();

    /// <summary>The inner view round a planet, and its moons (<see cref="SystemSprites.Inner"/>).</summary>
    public (List<SystemStamp> Stamps, WorldDesc[] Moons) Inner(SystemStoryState story, int star, SolarSystem system, int planet)
    {
        if (!_views.TryGetValue((story, star, planet, 0), out var view))
            _views[(story, star, planet, 0)] = view = (SystemSprites.Inner(system, planet), system.Moons(planet));
        return view;
    }

    /// <summary>The outer view at a zoom (<see cref="SystemSprites.Outer"/>).</summary>
    public List<SystemStamp> Outer(SystemStoryState story, int star, SolarSystem system, int zoom)
    {
        if (!_views.TryGetValue((story, star, -1, zoom), out var view))
            _views[(story, star, -1, zoom)] = view = (SystemSprites.Outer(system, zoom), Array.Empty<WorldDesc>());
        return view.Stamps;
    }
}
