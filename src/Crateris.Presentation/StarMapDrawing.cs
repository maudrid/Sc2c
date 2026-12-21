// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/planets/pstarmap.c
// DrawStarMap, GetSphereRect, DrawAutoPilot, DrawCursor, EraseCursor,
// flashCurrentLocation's draw and RepairMap; src/uqm/planets/scan.c
// RepairBackRect; src/libs/graphics/boxint.c BoxUnion; src/uqm/races.h
// RACE_COLORS through data/races.json), Copyright Paul Reiche, Fred Ford
// and Toys for Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Story;
using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>
/// The star map drawn as UQM draws it (stage 6b item 5), through
/// <see cref="UqmCanvas"/>: DrawStarMap's ground (hyperspace's black with a
/// dark blue grid, QuasiSpace's green), the fuel's reach (a grey filled
/// oval round the ship, its diameter twice the fuel on board, capped at
/// four universes; not in QuasiSpace), the grid every 500 universe units,
/// the spheres of influence (outline ovals in each race's colour, the one
/// the walk moves white, each labelled in the tiny font a little lighter,
/// kept inside the window), the stars (graphics.miscdata from frame 50 by
/// size and colour; QuasiSpace's green giants, the Arilou's homeworld a
/// super giant), the Arilou's portal while it's open, the autopilot's
/// dotted line from the ship, the cursor (frame 48, drawn over the map
/// kept as the extra screen, and erased by putting the extra screen back
/// under it), and the ship's flashing place (frame 49 filled in a grey).
/// <para>
/// It draws what the model asks (<see cref="StarMapScreen.Draws"/>, each
/// with the map as it stood then) and the spheres' walk as the map opens
/// (<see cref="Walk"/>, a <see cref="SphereRedraw"/> a frame: the whole map
/// or RepairMap's part round the moving sphere). The spheres are drawn at
/// <see cref="Spheres"/> (a player's known values, a race's at its races.h
/// index: during the walk, the walk's; after it, the walk's end); the fuel
/// circle at the fuel each drawing carries (<see cref="StarMapDraw.Fuel"/>)
/// and the portal as it carries it (<see cref="StarMapDraw.Portal"/>);
/// QuasiSpace is the model's, and so are the walk's portal and ship's place.
/// </para>
/// </summary>
public sealed class StarMapDrawing
{
    /// <summary>MiscDataFrame's sheet: the cursor, the flashing place and the stars.</summary>
    public const string Sheet = "graphics.miscdata";

    /// <summary>StarMapFrame (miscdata's 48): the cursor; 49 the flashing place; 50 on the stars.</summary>
    public const int CursorFrame = 48, FlashFrame = 49, StarFrame = 50;

    private const int W = UqmCanvas.SisScreenWidth, H = UqmCanvas.SisScreenHeight;
    private const int GridDelta = 500, SphereRadiusIncrement = 11;
    private const long MaxFuelDiameter = StarMapScreen.MaxFuelDiameter;
    private const short ArilouPortalX = StarMap.ArilouPortalX, ArilouPortalY = StarMap.ArilouPortalY;

    private static readonly Rgb Grid = Rgb.From15(0x00, 0x00, 0x07), QuasiGrid = Rgb.From15(0x00, 0x0B, 0x00),
        QuasiGround = Rgb.From15(0x00, 0x08, 0x00), FuelColor = Rgb.From15(0x03, 0x03, 0x03),
        AutopilotColor = Rgb.From15(0x04, 0x04, 0x1F), White = Rgb.From15(0x1F, 0x1F, 0x1F), Black = default;

    private readonly UqmCanvas _c;
    private readonly StarMapScreen _map;
    private readonly StarMap _stars;
    private readonly IReadOnlyList<Rgb?> _colors;
    private readonly Func<int, string> _label;
    private readonly UqmFont _tiny;

    /// <param name="canvas">The canvas (its frames graphics.miscdata's, its font tiny).</param>
    /// <param name="map">The map's model: whether it's QuasiSpace's, the portal, the zoom and origin the walk is drawn at.</param>
    /// <param name="stars">The stars (hyperspace's, with QuasiSpace's).</param>
    /// <param name="raceColors">Each race's sphere's colour (RACE_COLORS: races.json's), by its index; none black.</param>
    /// <param name="raceLabel">Each race's sphere's label (its race strings' second: the name on the map), by its index.</param>
    /// <param name="tiny">The tiny font, which the labels are measured in (TextRect).</param>
    public StarMapDrawing(UqmCanvas canvas, StarMapScreen map, StarMap stars, IReadOnlyList<Rgb?> raceColors,
        Func<int, string> raceLabel, UqmFont tiny)
    {
        _c = canvas;
        _map = map;
        _stars = stars;
        _colors = raceColors;
        _label = raceLabel;
        _tiny = tiny;
    }

    /// <summary>The known spheres drawn (a race's at its races.h index; strength 0 not drawn).</summary>
    public IReadOnlyList<KnownSphere> Spheres { get; set; } = Array.Empty<KnownSphere>();

    // What DrawStarMap reads of the map: the display's zoom and origin, the autopilot (null: none drawn), the ship and
    // its fuel (FuelOnBoard, hundredths of a unit: the fuel circle's radius in universe units), the portal open.
    private readonly record struct View(int Zoom, (short X, short Y) Origin, (short X, short Y)? Autopilot, (short X, short Y) Ship,
        long Fuel, bool Portal)
    {
        public short Dx(long ux) => StarMapScreen.UniverseToDisplayX(ux, Zoom, Origin.X);
        public short Dy(long uy) => StarMapScreen.UniverseToDisplayY(uy, Zoom, Origin.Y);
    }

    /// <summary>The model's drawings (<see cref="StarMapScreen.Draws"/>), in order.</summary>
    public void Draw(IEnumerable<StarMapDraw> draws)
    {
        foreach (var d in draws)
            Draw(d);
    }

    /// <summary>
    /// What the player's map asks to be drawn (stage 6b item 7,
    /// <see cref="Crateris.Core.Session.PlayerStarMap.TakePaints"/>): a
    /// redraw of the spheres' walk (<see cref="Walk"/>) or one of the
    /// model's drawings (<see cref="Draw(StarMapDraw)"/>), in order.
    /// </summary>
    public void Paint(IEnumerable<Crateris.Core.Session.StarMapPaint> paints)
    {
        foreach (var p in paints)
        {
            if (p.Walk is { } redraw)
                Walk(redraw, p.Known ?? Spheres);
            else if (p.Draw is { } d)
                Draw(d);
        }
    }

    /// <summary>One of the model's drawings.</summary>
    public void Draw(StarMapDraw d)
    {
        var view = new View(d.Zoom, d.Origin, d.Autopilot, d.Ship, d.Fuel, d.Portal);
        switch (d.Kind)
        {
            case StarMapDrawKind.Map:
                DrawStarMap(view, Spheres, null, false, null);
                _c.KeepExtra(new URect(UqmCanvas.SisOrgX, UqmCanvas.SisOrgY, W, H));   // LoadIntoExtraScreen
                DrawCursor(d.X, d.Y);
                break;
            case StarMapDrawKind.Cursor:
            {
                var old = _c.SetContext(_c.Space);
                EraseCursor(d.FromX, d.FromY);
                DrawCursor(d.X, d.Y);
                _c.SetContext(old);
                break;
            }
            case StarMapDrawKind.Flash:
            {
                var old = _c.SetContext(_c.Space);
                var oldColor = _c.SetForeground(Rgb.From15(d.Level, d.Level, d.Level));
                _c.FilledStamp(Sheet, FlashFrame, d.X, d.Y);
                _c.SetForeground(oldColor);
                _c.SetContext(old);
                break;
            }
        }
    }

    /// <summary>
    /// A redraw of the spheres' walk (UpdateMap's): the whole map with no
    /// fuel circle, autopilot or cursor (<c>DrawStarMap ((COUNT)~0, NULL)</c>),
    /// or RepairMap's part of it round the moving sphere's last and next
    /// places, the sphere white if the redraw says so; the spheres at
    /// <paramref name="known"/> (the walk's, as they are now). At the model's
    /// zoom and origin (StarMap's start: the farthest, centred).
    /// </summary>
    public void Walk(SphereRedraw redraw, IReadOnlyList<KnownSphere> known)
    {
        var view = new View(_map.Zoom, _map.Origin, null, _map.ShipPlace, 0, _map.PortalOpen);
        if (redraw.Whole)
        {
            DrawStarMap(view, known, null, true, null);
            return;
        }
        var last = RepairRect(view, redraw.From, redraw.Race);
        var next = RepairRect(view, known[redraw.Race], redraw.Race);
        DrawStarMap(view, known, redraw.White, true, RepairMap(last, next));
    }

    // GetSphereRect's repair rectangle, and the one more that UpdateMap adds to it.
    private URect RepairRect(View view, KnownSphere k, int race)
    {
        var (_, repair) = SphereRect(view, k, race);
        return new URect(repair.X, repair.Y, (short)(repair.W + 1), (short)(repair.H + 1));
    }

    // RepairMap's rectangle (the display's): room for the label (50 by 9 round the next place's middle) and both
    // places, within the display, its top rounded down to even.
    private static URect RepairMap(URect last, URect next)
    {
        var r = new URect { W = 50 };
        r.X = (short)(next.X + (next.W >> 1) - (r.W >> 1));
        if (r.X < 0)
            r.X = 0;
        else if (r.X + r.W >= W)
            r.X = W - r.W;
        r.H = 9;
        r.Y = (short)(next.Y + (next.H >> 1) - r.H);
        if (r.Y < 0)
            r.Y = 0;
        else if (r.Y + r.H >= H)
            r.Y = H - r.H;
        r = BoxUnionInto2(last, r);
        r = BoxUnionInto2(next, r);
        if (r.X < 0)
        {
            r.W += r.X;
            r.X = 0;
        }
        if (r.X + r.W > W)
            r.W = W - r.X;
        if (r.Y < 0)
        {
            r.H += r.Y;
            r.Y = 0;
        }
        if (r.Y + r.H > H)
            r.H = H - r.Y;
        r.H += r.Y & 1;
        r.Y &= ~1;
        return r;
    }

    // BoxUnion (boxint.c) writing the union over its first rectangle, as GetSphereRect calls it: the corner is
    // written first, so the first rectangle's far edges are taken from the union's corner.
    private static URect BoxUnionInto1(URect a, URect b)
    {
        a.X = Math.Min(a.X, b.X);
        a.Y = Math.Min(a.Y, b.Y);
        int w = Math.Max(a.X + a.W, b.X + b.W) - a.X, h = Math.Max(a.Y + a.H, b.Y + b.H) - a.Y;
        return new URect(a.X, a.Y, (short)w, (short)h);
    }

    // BoxUnion writing the union over its second rectangle, as RepairMap calls it.
    private static URect BoxUnionInto2(URect a, URect b)
    {
        b.X = Math.Min(a.X, b.X);
        b.Y = Math.Min(a.Y, b.Y);
        int w = Math.Max(a.X + a.W, b.X + b.W) - b.X, h = Math.Max(a.Y + a.H, b.Y + b.H) - b.Y;
        return new URect(b.X, b.Y, (short)w, (short)h);
    }

    // GetSphereRect: the sphere's rectangle on the display (its diameter, at least a pixel, round its centre) and
    // the rectangle to repair round it (the label's, kept off the display's edges, with the sphere's, a pixel more).
    private (URect Sphere, URect Repair) SphereRect(View view, KnownSphere k, int race)
    {
        long diameter = (long)(ushort)k.Strength * SphereRadiusIncrement;
        short w = (short)(view.Dx(diameter) - view.Dx(0));
        if (w < 0)
            w = (short)-w;
        else if (w == 0)
            w = 1;
        short h = (short)(view.Dy(diameter) - view.Dy(0));
        if (h < 0)
            h = (short)-h;
        else if (h == 0)
            h = 1;
        short x = (short)(view.Dx((short)k.X) - (w >> 1)), y = (short)(view.Dy((short)k.Y) - (h >> 1));
        var sphere = new URect(x, y, w, h);
        _c.SetFont("tiny");
        var (repair, _) = Label(race, (short)(x + (w >> 1)), (short)(y + (h >> 1) - 1));
        if (repair.X <= 0)
            repair.X = 1;
        else if (repair.X + repair.W >= W)
            repair.X = W - repair.W - 1;
        if (repair.Y <= 0)
            repair.Y = 1;
        else if (repair.Y + repair.H >= H)
            repair.Y = H - repair.H - 1;
        repair = BoxUnionInto1(repair, sphere);
        return (sphere, new URect(repair.X, repair.Y, (short)(repair.W + 1), (short)(repair.H + 1)));
    }

    // TextRect of a race's label centred at a baseline: its rectangle (the baseline and no size if nothing would be
    // drawn) and its count of characters as TextRect leaves TEXT.CharCount (GetStringLength's, cut at the text's end).
    private (URect Rect, int Count) Label(int race, short bx, short by)
    {
        string label = _label(race);
        if (label.Length == 0)
            return (new URect(bx, by, 0, 0), 0);
        var t = _tiny.Layout(label, bx, by, TextAlign.Center);
        return t.Drawn ? (new URect(t.X, t.Y, t.Width, t.Height), t.CharCount) : (new URect(bx, by, 0, 0), t.CharCount);
    }

    // DrawStarMap: update is race_update not 0 (the walk's: no fuel circle, no autopilot); white the race drawn
    // white (index + 1 == race_update); clip the repair's rectangle (the display's), null the whole map.
    private void DrawStarMap(View view, IReadOnlyList<KnownSphere> spheres, int? white, bool update, URect? clip)
    {
        _c.SetContext(_c.Space);
        if (clip is URect pc)
            _c.Space.Within = new URect(UqmCanvas.SisOrgX + pc.X, UqmCanvas.SisOrgY + pc.Y, pc.W, pc.H);
        bool quasi = _map.QuasiSpace;
        _c.SetForeground(quasi ? QuasiGrid : Grid);
        _c.SetBackground(quasi ? QuasiGround : Black);
        _c.Clear();

        // The fuel's reach.
        long diameter;
        if (!update && !quasi && (diameter = view.Fuel << 1) != 0)
        {
            if (diameter > MaxFuelDiameter)
                diameter = MaxFuelDiameter;
            short w = (short)(view.Dx(diameter) - view.Dx(0));
            if (w < 0)
                w = (short)-w;
            short h = (short)(view.Dy(diameter) - view.Dy(0));
            if (h < 0)
                h = (short)-h;
            short x = (short)(view.Dx(view.Ship.X) - (w >> 1)), y = (short)(view.Dy(view.Ship.Y) - (h >> 1));
            var old = _c.SetForeground(FuelColor);
            _c.FilledOval(new URect(x, y, w, h));
            _c.SetForeground(old);
        }

        // The grid: each row, and after each the columns again.
        for (int i = 9999 + 1; i >= 0; i -= GridDelta)
        {
            _c.FillRect(new URect(view.Dx(0), view.Dy(i), (short)(W << view.Zoom), 1));
            for (int j = 9999 + 1; j >= 0; j -= GridDelta)
                _c.FillRect(new URect(view.Dx(j), view.Dy(9999 + 1), 1, (short)(H << view.Zoom)));
        }

        // The spheres.
        if (!quasi)
        {
            for (int index = 0; index < spheres.Count; ++index)
            {
                var k = spheres[index];
                if (k.Strength == 0)
                    continue;
                var (r, repair) = SphereRect(view, k, index);
                bool shown = r.X < W && r.Y < H && r.X + r.W > 0 && r.Y + r.H > 0
                    && (clip is not URect c || (repair.X < c.X + c.W && repair.Y < c.Y + c.H
                        && repair.X + repair.W > c.X && repair.Y + repair.H > c.Y));
                if (!shown)
                    continue;
                var color = index < _colors.Count ? _colors[index] ?? Black : Black;
                _c.SetForeground(white == index ? White : color);
                _c.Oval(r, 0);
                _c.SetFont("tiny");
                short bx = (short)(r.X + (r.W >> 1)), by = (short)(r.Y + (r.H >> 1) - 1);
                var (t, count) = Label(index, bx, by);
                if (t.X <= 0)
                    bx = (short)(bx - (t.X - 1));
                else if (t.X + t.W >= W)
                    bx = (short)(bx - (t.X + t.W - W + 1));
                if (t.Y <= 0)
                    by = (short)(by - (t.Y - 1));
                else if (t.Y + t.H >= H)
                    by = (short)(by - (t.Y + t.H - H + 1));
                // The label a little lighter than the sphere.
                const int lighter = (0x03 << 3) | (0x03 >> 2);
                static byte Lighter(byte v) => v >= 0xFF - lighter ? (byte)0xFF : (byte)(v + lighter);
                _c.SetForeground(new Rgb(Lighter(color.R), Lighter(color.G), Lighter(color.B)));
                _c.Text(bx, by, TextAlign.Center, _label(index), count);
            }
        }

        // The stars.
        var stars = _stars.Of(quasi).Stars;
        foreach (var star in stars)
        {
            int frame = !quasi ? star.HyperspaceFrame
                : star.Number == StarMap.ArilouHome ? (int)StarSize.SuperGiant * Star.StarColors + (int)StarColor.Green
                : (int)StarSize.Giant * Star.StarColors + (int)StarColor.Green;
            _c.Stamp(Sheet, StarFrame + frame, view.Dx(star.X), view.Dy(star.Y));
        }

        // The portal.
        if (view.Portal)
        {
            var (px, py) = quasi ? (StarMap.QuasiPortalX, StarMap.QuasiPortalY) : (ArilouPortalX, ArilouPortalY);
            _c.Stamp(Sheet, StarFrame + (int)StarSize.Giant * Star.StarColors + (int)StarColor.Green, view.Dx(px), view.Dy(py));
        }

        if (!update && view.Autopilot is { } ap)
            DrawAutoPilot(view, ap);

        if (clip is not null)
            _c.Space.Within = null;
    }

    // DrawAutoPilot: a dotted line (every other point of Bresenham's) from the ship to the autopilot's point.
    private void DrawAutoPilot(View view, (short X, short Y) to)
    {
        short x = view.Dx(view.Ship.X), y = view.Dy(view.Ship.Y);
        short dx = (short)(view.Dx(to.X) - x), xincr = 1;
        if (dx < 0)
        {
            xincr = -1;
            dx = (short)-dx;
        }
        dx = (short)(dx << 1);
        short dy = (short)(view.Dy(to.Y) - y), yincr = 1;
        if (dy < 0)
        {
            yincr = -1;
            dy = (short)-dy;
        }
        dy = (short)(dy << 1);
        short cycle = dx >= dy ? dx : dy;
        short delta, xerror, yerror;
        delta = xerror = yerror = (short)(cycle >> 1);
        _c.SetForeground(AutopilotColor);
        delta = (short)(delta & ~1);
        while (delta-- != 0)
        {
            if ((delta & 1) == 0)
                _c.Point(x, y);
            if ((xerror = (short)(xerror - dx)) <= 0)
            {
                x = (short)(x + xincr);
                xerror = (short)(xerror + cycle);
            }
            if ((yerror = (short)(yerror - dy)) <= 0)
            {
                y = (short)(y + yincr);
                yerror = (short)(yerror + cycle);
            }
        }
    }

    private void DrawCursor(short x, short y) => _c.Stamp(Sheet, CursorFrame, x, y);

    // EraseCursor: the cursor's frame at its place, cut to the display, put back from the extra screen
    // (RepairBackRect: in the screen's coordinates, its top rounded down to even).
    private void EraseCursor(short x, short y)
    {
        var r = _c.FrameRect(Sheet, CursorFrame);
        if ((r.X += x) < 0)
        {
            r.W += r.X;
            r.X = 0;
        }
        else if (r.X + r.W >= W)
            r.W = W - r.X;
        if ((r.Y += y) < 0)
        {
            r.H += r.Y;
            r.Y = 0;
        }
        else if (r.Y + r.H >= H)
            r.H = H - r.Y;
        var clip = _c.ClipRect;
        var at = new URect(r.X + clip.X, r.Y + clip.Y, r.W, r.H);
        at.H += at.Y & 1;
        at.Y &= ~1;
        _c.FromExtra(at);
    }
}
