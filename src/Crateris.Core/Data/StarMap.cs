// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json;

namespace Crateris.Core.Data;

/// <summary>Star sizes (STAR_TYPE in plandata.h).</summary>
public enum StarSize { Dwarf = 0, Giant = 1, SuperGiant = 2 }

/// <summary>Star colours (STAR_COLOR in plandata.h).</summary>
public enum StarColor { Blue = 0, Green = 1, Orange = 2, Red = 3, White = 4, Yellow = 5 }

/// <summary>
/// One star of the map (STAR_DESC). <see cref="Special"/> is the name of its
/// special generator (STAR_DESC.Index, for example "SOL_DEFINED"), or null.
/// <see cref="NamePrefix"/> and <see cref="NamePostfix"/> are STAR_DESC's
/// Prefix and Postfix: what its name is made of, in the game strings
/// (<see cref="Crateris.Core.Content.Names.Cluster"/>).
/// </summary>
public sealed record Star(int Number, short X, short Y, StarSize Size, StarColor Color, string? Special,
    int NamePrefix = 0, int NamePostfix = 0)
{
    /// <summary>GetRandomSeedForStar: MAKE_DWORD (x, y).</summary>
    public uint Seed => ((uint)(ushort)Y << 16) | (ushort)X;

    /// <summary>NUM_STAR_COLORS.</summary>
    public const int StarColors = 6;

    /// <summary>The star's frame of the hyperspace stars (AddStars: STAR_TYPE * NUM_STAR_COLORS + STAR_COLOR).</summary>
    public int HyperspaceFrame => (int)Size * StarColors + (int)Color;
}

/// <summary>The stars of the map, from data/starmap.json, in UQM's order.</summary>
public sealed class StarMap
{
    private StarMap(IReadOnlyList<Star> stars, StarMap? quasiSpace = null, IReadOnlyList<(short X, short Y)>? exits = null)
    {
        Stars = stars;
        _quasiSpace = quasiSpace;
        QuasiExits = exits ?? Array.Empty<(short, short)>();
    }

    private readonly StarMap? _quasiSpace;

    public IReadOnlyList<Star> Stars { get; }

    /// <summary>
    /// QuasiSpace's stars (stage 3c item 9: star_array from
    /// NUM_SOLAR_SYSTEMS + 1, FindStar's while ARILOU_SPACE_SIDE is 2 or
    /// more), in QuasiSpace's coordinates, each numbered by its place
    /// among them: the 15 vortices (<see cref="QuasiVortices"/>), then the
    /// Arilou's homeworld (<see cref="ArilouHome"/>). Itself for
    /// QuasiSpace's own map (which has none).
    /// </summary>
    public StarMap QuasiSpace => _quasiSpace ?? this;

    /// <summary>
    /// Where each QuasiSpace vortex leads out, in hyperspace's coordinates,
    /// by its number (QUASISPACE_PORTALS_HYPERSPACE_ENDPOINTS, hyper.h:
    /// InterplanetaryTransition's index); empty for QuasiSpace's own map.
    /// </summary>
    public IReadOnlyList<(short X, short Y)> QuasiExits { get; }

    /// <summary>NUM_SOLAR_SYSTEMS: the stars of the hyperspace map.</summary>
    public const int SolarSystemCount = 502;

    /// <summary>NUM_HYPER_VORTICES (starmap.c): QuasiSpace's vortices, the stars before the Arilou's homeworld.</summary>
    public const int QuasiVortices = 15;

    /// <summary>The Arilou's homeworld's number among QuasiSpace's stars (the last, at ARILOU_HOME_X, ARILOU_HOME_Y).</summary>
    public const int ArilouHome = QuasiVortices;

    /// <summary>ARILOU_SPACE_X, ARILOU_SPACE_Y (hyper.h): the Arilou's monthly portal in hyperspace, universe units.</summary>
    public const short ArilouPortalX = 438, ArilouPortalY = 6372;

    /// <summary>QUASI_SPACE_X, QUASI_SPACE_Y (hyper.h): the same portal's place in QuasiSpace, where every way in arrives.</summary>
    public const short QuasiPortalX = 5000, QuasiPortalY = 5000;

    public static StarMap Load(string dataDirectory)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dataDirectory, "starmap.json")));
        var stars = Read(doc.RootElement.GetProperty("stars"));
        if (stars.Count != SolarSystemCount)
            throw new InvalidDataException($"starmap.json: {stars.Count} stars, expected {SolarSystemCount}");
        var quasi = Read(doc.RootElement.GetProperty("quasispace"));
        if (quasi.Count != QuasiVortices + 1)
            throw new InvalidDataException($"starmap.json: {quasi.Count} QuasiSpace stars, expected {QuasiVortices + 1}");
        var exits = doc.RootElement.GetProperty("quasispace_exits").EnumerateArray()
            .Select(e => ((short)e.GetProperty("x").GetInt32(), (short)e.GetProperty("y").GetInt32())).ToList();
        if (exits.Count != QuasiVortices)
            throw new InvalidDataException($"starmap.json: {exits.Count} QuasiSpace exits, expected {QuasiVortices}");
        foreach (var list in new[] { stars, quasi })
        {
            for (int i = 1; i < list.Count; ++i)
            {
                if (list[i].Y < list[i - 1].Y)
                    throw new InvalidDataException("starmap.json: stars must be sorted by y");
            }
        }
        return new StarMap(stars, new StarMap(quasi), exits);
    }

    private static List<Star> Read(JsonElement list)
    {
        var stars = new List<Star>();
        foreach (var s in list.EnumerateArray())
        {
            var special = s.GetProperty("special");
            stars.Add(new Star(
                stars.Count,
                (short)s.GetProperty("x").GetInt32(),
                (short)s.GetProperty("y").GetInt32(),
                ParseSize(s.GetProperty("size").GetString()!),
                ParseColor(s.GetProperty("color").GetString()!),
                special.ValueKind == JsonValueKind.Null ? null : special.GetString(),
                s.GetProperty("name_prefix").GetInt32(),
                s.GetProperty("name_postfix").GetInt32()));
        }
        return stars;
    }

    /// <summary>The stars a ship's space has: hyperspace's, or QuasiSpace's while it's there.</summary>
    public StarMap Of(bool quasiSpace) => quasiSpace ? QuasiSpace : this;

    /// <summary>Stars with y in [minY, maxY], found by binary search (the map is sorted by y, as UQM's FindStar relies on).</summary>
    public IEnumerable<Star> InYRange(int minY, int maxY)
    {
        int lo = 0, hi = Stars.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (Stars[mid].Y < minY)
                lo = mid + 1;
            else
                hi = mid;
        }
        for (int i = lo; i < Stars.Count && Stars[i].Y <= maxY; ++i)
            yield return Stars[i];
    }

    /// <summary>The star at exactly these universe coordinates, or null.</summary>
    public Star? At(short x, short y) => Stars.FirstOrDefault(s => s.X == x && s.Y == y);

    private static StarSize ParseSize(string s) => s switch
    {
        "DWARF_STAR" => StarSize.Dwarf,
        "GIANT_STAR" => StarSize.Giant,
        "SUPER_GIANT_STAR" => StarSize.SuperGiant,
        _ => throw new InvalidDataException($"unknown star size {s}"),
    };

    private static StarColor ParseColor(string s) => s switch
    {
        "BLUE_BODY" => StarColor.Blue,
        "GREEN_BODY" => StarColor.Green,
        "ORANGE_BODY" => StarColor.Orange,
        "RED_BODY" => StarColor.Red,
        "WHITE_BODY" => StarColor.White,
        "YELLOW_BODY" => StarColor.Yellow,
        _ => throw new InvalidDataException($"unknown star colour {s}"),
    };
}
