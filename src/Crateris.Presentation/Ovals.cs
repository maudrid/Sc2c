// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/planets/oval.c DrawOval and
// DrawFilledOval; src/libs/graphics/clipline.c _clip_line's test of whether
// a line meets a rectangle), Copyright Paul Reiche, Fred Ford and Toys for
// Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Presentation;

/// <summary>What one of an oval's primitives is.</summary>
public enum OvalPrimKind
{
    /// <summary>A point (POINT_PRIM) at (X, Y).</summary>
    Point,

    /// <summary>A filled rectangle (RECTFILL_PRIM): (X, Y), B wide and C high.</summary>
    Rect,

    /// <summary>A line (DrawLine) from (X, Y) to (B, C), both ends drawn.</summary>
    Line,
}

/// <summary>One primitive of an oval, as oval.c hands it to DrawBatch or DrawLine.</summary>
public readonly record struct OvalPrim(OvalPrimKind Kind, int X, int Y, int B = 0, int C = 0);

/// <summary>
/// UQM's ovals (planets/oval.c, stage 6b item 5): the star map's spheres
/// (<see cref="Outline"/>, DrawOval) and the fuel's reach
/// (<see cref="Filled"/>, DrawFilledOval), Bresenham's midpoint ellipse in
/// the rectangle's width and height. An oval a pixel wide or high, or
/// less, is a line (DrawLine) from its rectangle's corner. DrawOval draws
/// only the quarters that may show in the space window
/// (<see cref="VisibleQuarters"/>: SIS_SCREEN_WIDTH by SIS_SCREEN_HEIGHT at
/// the context's origin, which oval.c takes for granted: it's only drawn
/// in the space window); each point is drawn once for each quarter shown,
/// the fourth first, every <c>offPixels + 1</c>-th step (0: every one). A
/// COORD is 16 bits and a <c>long</c> 64 (UQM's 64-bit builds, which the
/// recordings are from; where <c>long</c> is 32 bits, oval.c's squares and
/// the sums its loop makes of them overflow for an oval from about 2,000
/// pixels across, which comes out differently: its halving of the squares
/// starts only at about 2,100).
/// </summary>
public static class Ovals
{
    /// <summary>DrawOval's quarters (bits 0 to 3: FIRST_QUAD, the top right, to FOURTH_QUAD, the bottom right).</summary>
    public const int AllQuarters = 0xF;

    private const int Width = UqmCanvas.SisScreenWidth, Height = UqmCanvas.SisScreenHeight;

    /// <summary>
    /// DrawOval's quarters that may show (quad_visible), for a rectangle in
    /// the space window's coordinates: a quarter whose corner of the
    /// rectangle is inside the window, or whose chord (from the top's or the
    /// bottom's middle to the left's or the right's) meets it (_clip_line).
    /// 0 for none (nothing drawn); not asked of a rectangle a pixel wide or
    /// high (a line).
    /// </summary>
    public static int VisibleQuarters(URect r)
    {
        short fx = (short)r.X, fy = (short)r.Y;
        short sx = (short)(fx + r.W - 1), sy = (short)(fy + r.H - 1);
        if (sx <= fx || sy <= fy)
            return 0;
        short mx = (short)((fx + sx) >> 1), my = (short)((fy + sy) >> 1);
        bool InY(short y) => y >= 0 && y < Height;
        bool InX(short x) => x >= 0 && x < Width;
        int quads = 0;
        if ((InY(fy) && InX(sx)) || ClipLine(mx, fy, sx, my))
            quads |= 1;
        if ((InY(fy) && InX(fx)) || ClipLine(mx, fy, fx, my))
            quads |= 2;
        if ((InY(sy) && InX(fx)) || ClipLine(mx, sy, fx, my))
            quads |= 4;
        if ((InY(sy) && InX(sx)) || ClipLine(mx, sy, sx, my))
            quads |= 8;
        return quads;
    }

    /// <summary>
    /// DrawOval's primitives for a rectangle (in the coordinates they're
    /// drawn in), its quarters shown (<see cref="VisibleQuarters"/>, which
    /// takes the window's coordinates) and its points skipped between those
    /// drawn (num_off_pixels).
    /// </summary>
    public static List<OvalPrim> Outline(URect r, int offPixels, int quarters)
    {
        var prims = new List<OvalPrim>();
        if (Degenerate(r, prims))
            return prims;
        if ((quarters & AllQuarters) == 0)
            return prims;
        var (a0, b0, aSq, bSq, twoASq, twoBSq, d, dy) = Start(r);
        long dx = 0;
        short x = 0, y = b0;
        int off = 0;   // a COUNT
        short a = (short)(a0 + r.X), b = (short)(b0 + r.Y);

        void Points()
        {
            // DrawBatch follows the links from the last quarter shown to the first.
            for (int q = 3; q >= 0; --q)
            {
                if ((quarters & (1 << q)) == 0)
                    continue;
                short px = q is 0 or 3 ? (short)(a + x) : (short)(a - x);
                short py = q is 0 or 1 ? (short)(b - y) : (short)(b + y);
                prims.Add(new OvalPrim(OvalPrimKind.Point, px, py));
            }
        }

        while (dx < dy)
        {
            if (off-- == 0)
            {
                Points();
                off = offPixels;
            }
            if (d > 0)
            {
                --y;
                dy -= twoASq;
                d -= dy;
            }
            ++x;
            dx += twoBSq;
            d += bSq + dx;
        }
        d += ((((aSq - bSq) * 3) >> 1) - (dx + dy)) >> 1;
        while (y >= 0)
        {
            if (off-- == 0)
            {
                Points();
                off = offPixels;
            }
            if (d < 0)
            {
                ++x;
                dx += twoBSq;
                d += dx;
            }
            --y;
            dy -= twoASq;
            d += aSq - dy;
        }
        return prims;
    }

    /// <summary>DrawFilledOval's primitives for a rectangle: a row a pair, the bottom one first.</summary>
    public static List<OvalPrim> Filled(URect r)
    {
        var prims = new List<OvalPrim>();
        if (Degenerate(r, prims))
            return prims;
        var (a0, b0, aSq, bSq, twoASq, twoBSq, d, dy) = Start(r);
        long dx = 0;
        short x = 0, y = b0;
        short a = (short)(a0 + r.X), b = (short)(b0 + r.Y);

        void Rows()
        {
            short left = (short)(a - x), width = (short)((x << 1) + 1);
            prims.Add(new OvalPrim(OvalPrimKind.Rect, left, (short)(b + y), width, 1));
            prims.Add(new OvalPrim(OvalPrimKind.Rect, left, (short)(b - y), width, 1));
        }

        while (dx < dy)
        {
            if (d > 0)
            {
                Rows();
                --y;
                dy -= twoASq;
                d -= dy;
            }
            ++x;
            dx += twoBSq;
            d += bSq + dx;
        }
        d += ((((aSq - bSq) * 3) >> 1) - (dx + dy)) >> 1;
        while (y >= 0)
        {
            Rows();
            if (d < 0)
            {
                ++x;
                dx += twoBSq;
                d += dx;
            }
            --y;
            dy -= twoASq;
            d += aSq - dy;
        }
        return prims;
    }

    // A rectangle a pixel wide or high, or less: DrawLine from its corner to its far corner (no less than the first).
    private static bool Degenerate(URect r, List<OvalPrim> prims)
    {
        short fx = (short)r.X, fy = (short)r.Y;
        short sx = (short)(fx + r.W - 1), sy = (short)(fy + r.H - 1);
        if (sx > fx && sy > fy)
            return false;
        if (sx < fx)
            sx = fx;
        if (sy < fy)
            sy = fy;
        prims.Add(new OvalPrim(OvalPrimKind.Line, fx, fy, sx, sy));
        return true;
    }

    // The midpoint algorithm's start: the half axes (SIZEs), the squares (halved while 2A²B overflows a long, which
    // with 64 bits it never does here), and the first decision and step.
    private static (short A, short B, long ASq, long BSq, long TwoASq, long TwoBSq, long D, long Dy) Start(URect r)
    {
        short a = (short)((short)r.W >> 1), b = (short)((short)r.H >> 1);
        long aSq = ((long)a * a) << 1, bSq = ((long)b * b) << 1, twoASq, dy;
        do
        {
            aSq >>= 1;
            bSq >>= 1;
            twoASq = aSq << 1;
            dy = twoASq * b;
        } while (dy / b != twoASq);
        long twoBSq = bSq << 1;
        long d = bSq - (dy >> 1) + (aSq >> 2);
        return (a, b, aSq, bSq, twoASq, twoBSq, d, dy);
    }

    /// <summary>
    /// _clip_line's verdict (clipline.c): whether the line from (x1, y1) to
    /// (x2, y2) has a part inside the space window (0, 0, SIS_SCREEN_WIDTH,
    /// SIS_SCREEN_HEIGHT), in UQM's arithmetic (COORDs and SIZEs of 16 bits).
    /// </summary>
    internal static bool ClipLine(short x1, short y1, short x2, short y2)
    {
        short xmin = 0, ymin = 0, xmax = Width - 1, ymax = Height - 1;
        if (x1 > x2)
        {
            (x1, x2) = (x2, x1);
            (y1, y2) = (y2, y1);
        }
        if (x1 > xmax || x2 < xmin || (y1 > ymax && y2 > ymax) || (y1 < ymin && y2 < ymin))
            return false;
        short x0 = 0, y0 = 0;
        short adx = (short)((x2 - x1) << 1), ady = (short)((y2 - y1) << 1);
        if (ady == 0 || adx == 0)
            return true;   // a straight line: clipped, never refused
        short p = x1;
        short ex1 = (short)(x2 - p);
        xmin = (short)(xmin - p);
        xmax = (short)(xmax - p);
        p = y1;
        short ey1;
        if (ady > 0)
        {
            ey1 = (short)(y2 - p);
            ymin = (short)(ymin - p);
            ymax = (short)(ymax - p);
        }
        else
        {
            ey1 = (short)(p - y2);
            ymin = (short)(p - ymin);
            ymax = (short)(p - ymax);
            (ymin, ymax) = (ymax, ymin);
            ady = (short)-ady;
        }
        if (adx > ady)
        {
            short half = (short)(adx >> 1);
            if (x0 < xmin)
            {
                x0 = xmin;
                if ((y0 = (short)(((long)ady * x0 + half) / adx)) > ymax)
                    return false;
            }
            if (ex1 > xmax)
            {
                ex1 = xmax;
                if ((ey1 = (short)(((long)ady * ex1 + half) / adx)) < ymin)
                    return false;
            }
            if (y0 < ymin)
            {
                y0 = ymin;
                if ((x0 = (short)(((long)adx * y0 - half + (ady - 1)) / ady)) > xmax)
                    return false;
            }
            if (ey1 > ymax)
            {
                ey1 = ymax;
                if ((ex1 = (short)(((long)adx * (ey1 + 1) - half + (ady - 1)) / ady - 1)) < xmin)
                    return false;
            }
        }
        else
        {
            short half = (short)(ady >> 1);
            if (y0 < ymin)
            {
                y0 = ymin;
                if ((x0 = (short)(((long)adx * y0 + half) / ady)) > xmax)
                    return false;
            }
            if (ey1 > ymax)
            {
                ey1 = ymax;
                if ((ex1 = (short)(((long)adx * ey1 + half) / ady)) < xmin)
                    return false;
            }
            if (x0 < xmin)
            {
                x0 = xmin;
                if ((y0 = (short)(((long)ady * x0 - half + (adx - 1)) / adx)) > ymax)
                    return false;
            }
            if (ex1 > xmax)
            {
                ex1 = xmax;
                if ((ey1 = (short)(((long)ady * (ex1 + 1) - half + (adx - 1)) / adx - 1)) < ymin)
                    return false;
            }
        }
        return true;
    }
}
