// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/planets/pstarmap.c
// UpdateMap and GetSphereRect's sphere rectangle),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and
// the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Story;

namespace Crateris.Core.Hyperspace;

/// <summary>
/// A redraw of the star map as the spheres' walk makes it
/// (<see cref="SphereWalk"/>): the whole map (<see cref="Whole"/>,
/// UpdateMap's first <c>DrawStarMap ((COUNT)~0, NULL)</c>) or a repair
/// round a sphere (RepairMap: the part round the moving sphere's old and
/// new places, the map drawn as a whole would draw it there), with the
/// race whose sphere is drawn white (<see cref="White"/>, the moving one;
/// null for none: the whole map's draw, a sphere's last repair once it
/// has moved, <c>RepairMap ((COUNT)~0, ...)</c>, and a repair while the
/// moving sphere has shrunk to 0, which DrawStarMap doesn't draw,
/// pstarmap.c:420). The spheres are drawn at the walk's
/// <see cref="SphereWalk.Known"/> values as they are then, those at
/// strength 0 not at all. A repair names the race whose sphere is moving
/// (<see cref="Race"/>, white or not) and its known sphere at the last
/// repair of the same walk of its centre or strength, or at that walk's
/// start (<see cref="From"/>): RepairMap's rectangle is the part round the
/// sphere's place then and now (its last and next rectangles), which the
/// drawing makes, as it needs the label's width (stage 6b item 5).
/// </summary>
public readonly record struct SphereRedraw(bool Whole, int? White, int Race = -1, KnownSphere From = default);

/// <summary>
/// The spheres' walk as a player's star map opens outside QuasiSpace
/// (stage 6b item 4, co-op rule 12, question 15): UQM's UpdateMap
/// (pstarmap.c:1375-1564) on the player's own known values, walking each
/// tracked race's known centre to its actual one, then its known strength
/// to its actual one, a step at a time (Bresenham's for the centre), with
/// a redraw each time the sphere's rectangle on the map has changed and
/// 32 steps of the centre or 16 of the strength have passed, the moving
/// sphere white; a sphere's strength walked to 0 stops being tracked.
/// Any key cuts it short (AnyButtonPress, asked before each race and
/// before each redraw, once every key held as the walk starts has come up:
/// the rest of the spheres are put at their actual values with no more
/// redraws).
///
/// UQM's walk runs at the drawing's pace; the port's runs a redraw a frame
/// (question 15): <see cref="Frame"/> takes the walk to its next redraw,
/// asking each AnyButtonPress on the way the frame's keys. The map's own
/// whole drawing (StarMap's <c>DrawStarMap (0, (RECT*)-1)</c>) follows the
/// walk's end. The map at UpdateMap's time is at its farthest zoom and
/// centred (StarMap's start), which the spheres' rectangles are taken at
/// (GetSphereRect's; its repair rectangle is the drawing's).
/// </summary>
public sealed class SphereWalk
{
    /// <summary>SPHERE_RADIUS_INCREMENT (units.h): a strength's step, in universe units of the sphere's diameter.</summary>
    public const int SphereRadiusIncrement = 11;

    private readonly KnownSphere[] _known;
    private readonly KnownSphere[] _actual;
    private readonly IEnumerator<SphereRedraw?> _run;
    // The answer to the AnyButtonPress the walk is asking (the run yields null to ask it).
    private bool _pressed;

    /// <summary>
    /// A walk from <paramref name="known"/> (a player's known spheres, a
    /// race's at its races.h index; strength 0 for one not tracked, which
    /// the walk leaves alone) to <paramref name="actual"/> (the races'
    /// actual spheres, at the same indexes; only the tracked races' are
    /// read). Nothing walks until <see cref="Next"/> or <see cref="Frame"/>.
    /// </summary>
    public SphereWalk(IReadOnlyList<KnownSphere> known, IReadOnlyList<KnownSphere> actual)
    {
        if (actual.Count < known.Count)
            throw new ArgumentException("an actual sphere is needed for every known one", nameof(actual));
        _known = known.ToArray();
        _actual = actual.Take(known.Count).ToArray();
        _run = Run();
    }

    /// <summary>The known spheres as the walk has them (the latest redraw's), a race's at its index.</summary>
    public IReadOnlyList<KnownSphere> Known => _known;

    /// <summary>How many times the walk has asked AnyButtonPress.</summary>
    public int Checks { get; private set; }

    /// <summary>Whether the walk has ended (every tracked race at its actual values).</summary>
    public bool Done { get; private set; }

    /// <summary>Whether a key cut the walk short (UpdateMap's Interrupted).</summary>
    public bool Interrupted { get; private set; }

    /// <summary>
    /// The walk to its next redraw, asking <paramref name="anyButtonPress"/>
    /// at each AnyButtonPress on the way: the redraw, its spheres at
    /// <see cref="Known"/>; or null once the walk has ended (then
    /// <see cref="Known"/> holds the actual values).
    /// </summary>
    public SphereRedraw? Next(Func<bool> anyButtonPress)
    {
        while (!Done)
        {
            if (!_run.MoveNext())
            {
                Done = true;
                break;
            }
            if (_run.Current is { } redraw)
                return redraw;
            _pressed = anyButtonPress();
            ++Checks;
        }
        return null;
    }

    /// <summary>
    /// A frame of the map's view while the walk goes on (one redraw a
    /// frame, question 15): to the next redraw with <paramref name="anyKey"/>
    /// (whether any key is down this frame) the answer to every
    /// AnyButtonPress on the way; null once it has ended.
    /// </summary>
    public SphereRedraw? Frame(bool anyKey) => Next(() => anyKey);

    // GetSphereRect's rectangle at the map's farthest zoom, centred (StarMap's
    // start): the sphere's diameter on the display, at least a pixel, round
    // its known centre. COORDs, as UQM's RECT holds them.
    private static (short X, short Y, short Width, short Height) Rect(KnownSphere k)
    {
        const int zoom = 0;
        const short ox = StarMapScreen.CenterX, oy = StarMapScreen.CenterY;
        long diameter = (ushort)k.Strength * SphereRadiusIncrement;
        short width = (short)(StarMapScreen.UniverseToDisplayX(diameter, zoom, ox) - StarMapScreen.UniverseToDisplayX(0, zoom, ox));
        if (width < 0)
            width = (short)-width;
        else if (width == 0)
            width = 1;
        short height = (short)(StarMapScreen.UniverseToDisplayY(diameter, zoom, oy) - StarMapScreen.UniverseToDisplayY(0, zoom, oy));
        if (height < 0)
            height = (short)-height;
        else if (height == 0)
            height = 1;
        short x = (short)(StarMapScreen.UniverseToDisplayX((short)k.X, zoom, ox) - (width >> 1));
        short y = (short)(StarMapScreen.UniverseToDisplayY((short)k.Y, zoom, oy) - (height >> 1));
        return (x, y, width, height);
    }

    // C's "delta--": the value before, the variable one less (a SIZE's).
    private static short PostDecrement(ref short v)
    {
        short was = v;
        v = (short)(v - 1);
        return was;
    }

    // UpdateMap, yielding null where it asks AnyButtonPress (the answer then
    // in _pressed) and each redraw.
    private IEnumerator<SphereRedraw?> Run()
    {
        bool buttonState = true;   // "assume a button down"
        bool mapDrawn = false;
        for (int race = 0; race < _known.Length; ++race)
        {
            if (buttonState)
            {
                yield return null;
                if (!_pressed)
                    buttonState = false;
            }
            else
            {
                if (!Interrupted)
                {
                    yield return null;
                    Interrupted = _pressed;
                }
                if (Interrupted)
                    mapDrawn = true;
            }

            if (_known[race].Strength == 0)
                continue;
            var actual = _actual[race];

            // The centre: known_loc walked to loc.
            short dx = (short)(actual.X - _known[race].X), dy = (short)(actual.Y - _known[race].Y);
            if (dx != 0 || dy != 0)
            {
                short xincr, yincr;
                if (dx >= 0)
                    xincr = 1;
                else
                {
                    xincr = -1;
                    dx = (short)-dx;
                }
                dx = (short)(dx << 1);
                if (dy >= 0)
                    yincr = 1;
                else
                {
                    yincr = -1;
                    dy = (short)-dy;
                }
                dy = (short)(dy << 1);
                short cycle = dx >= dy ? dx : dy;
                short delta, xerror, yerror;
                delta = xerror = yerror = (short)(cycle >> 1);

                if (!mapDrawn)
                {
                    yield return new SphereRedraw(true, null);
                    mapDrawn = true;
                }
                var r0 = Rect(_known[race]);
                var from = _known[race];   // RepairMap's last rectangle's sphere
                bool visibleChange = false, cut = false;
                (short X, short Y, short Width, short Height) r1;
                do
                {
                    do
                    {
                        var k = _known[race];
                        if ((xerror = (short)(xerror - dx)) <= 0)
                        {
                            k = k with { X = (short)(k.X + xincr) };
                            xerror = (short)(xerror + cycle);
                        }
                        if ((yerror = (short)(yerror - dy)) <= 0)
                        {
                            k = k with { Y = (short)(k.Y + yincr) };
                            yerror = (short)(yerror + cycle);
                        }
                        _known[race] = k;
                        r1 = Rect(k);
                    } while (PostDecrement(ref delta) != 0 && ((delta & 0x1F) != 0 || (r0.X == r1.X && r0.Y == r1.Y)));

                    if (buttonState)
                    {
                        yield return null;
                        if (!_pressed)
                            buttonState = false;
                    }
                    else
                    {
                        if (!Interrupted)
                        {
                            yield return null;
                            Interrupted = _pressed;
                        }
                        if (Interrupted)
                        {
                            mapDrawn = true;
                            cut = true;
                            break;   // goto DoneSphereMove
                        }
                    }

                    if (r0.X != r1.X || r0.Y != r1.Y)
                    {
                        visibleChange = true;
                        yield return new SphereRedraw(false, race, race, from);
                        from = _known[race];
                    }
                } while (delta >= 0);
                if (!cut && visibleChange)
                    yield return new SphereRedraw(false, null, race, from);
                // DoneSphereMove:
                _known[race] = _known[race] with { X = actual.X, Y = actual.Y };
            }

            // The strength: known_strength walked to actual_strength, a step at a time.
            short sdelta = (short)(actual.Strength - _known[race].Strength);
            if (sdelta != 0)
            {
                if (!mapDrawn)
                {
                    yield return new SphereRedraw(true, null);
                    mapDrawn = true;
                }
                short step;
                if (sdelta > 0)
                    step = 1;
                else
                {
                    sdelta = (short)-sdelta;
                    step = -1;
                }
                --sdelta;

                var r0 = Rect(_known[race]);
                var from = _known[race];
                bool visibleChange = false, cut = false;
                (short X, short Y, short Width, short Height) r1;
                do
                {
                    do
                    {
                        _known[race] = _known[race] with { Strength = (ushort)(_known[race].Strength + step) };
                        r1 = Rect(_known[race]);
                    } while (PostDecrement(ref sdelta) != 0 && ((sdelta & 0xF) != 0 || r0.Height == r1.Height));

                    if (buttonState)
                    {
                        yield return null;
                        if (!_pressed)
                            buttonState = false;
                    }
                    else
                    {
                        if (!Interrupted)
                        {
                            yield return null;
                            Interrupted = _pressed;
                        }
                        if (Interrupted)
                        {
                            mapDrawn = true;
                            cut = true;
                            break;   // goto DoneSphereGrowth
                        }
                    }

                    if (r0.Height != r1.Height)
                    {
                        visibleChange = true;
                        // A sphere shrunk to 0 isn't drawn (DrawStarMap draws those with a known strength).
                        yield return new SphereRedraw(false, _known[race].Strength != 0 ? race : null, race, from);
                        from = _known[race];
                    }
                } while (sdelta >= 0);
                if (!cut && (visibleChange || r0.Width != r1.Width))
                    yield return new SphereRedraw(false, null, race, from);
                // DoneSphereGrowth:
                _known[race] = _known[race] with { Strength = actual.Strength };
            }
        }
    }
}
