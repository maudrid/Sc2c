// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json;
using System.Text.Json.Nodes;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Session;
using Crateris.Core.World;
using Crateris.Core.Story;
using Crateris.Core.Systems;
using Crateris.Presentation;
using Xunit;

namespace Crateris.Core.Tests;

/// <summary>
/// The star map's drawing (docs/plans/stage-6.md, 6b item 5) against what
/// UQM's own map draws (tests/golden/starmap-draw.json, recorded by
/// golden/starmap.c built with RECORD_DRAW): each scenario's steps go to
/// the port's model as <see cref="StarMapScreenTests"/> sends them, the
/// spheres' walk runs as the map opens (its redraws drawn one by one), and
/// the drawing calls each step makes (<see cref="StarMapDrawing"/> over
/// the model's <see cref="StarMapScreen.Draws"/>) are UQM's, call by call:
/// the ground, the fuel circle, the grid, the spheres and their labels,
/// the stars, the portal, the autopilot's dotted line, the cursor and its
/// erasing, the flashing place, and the walk's repairs and their clip
/// rectangles. The ovals' pixels are <see cref="OvalsTests"/>'.
/// </summary>
[Trait("Topic", "drawing")]
public class StarMapDrawingTests
{
    private const string Sheet = StarMapDrawing.Sheet;
    private static readonly JsonElement Root = Golden.Load("starmap-draw");
    private static readonly JsonElement Recorded = Root.GetProperty("scenarios");
    private static readonly List<JsonElement> Maps = Root.GetProperty("maps").EnumerateArray().ToList();
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

    private sealed record Content(Names Names, UqmFont Tiny, JoystickAlphabet? Joy);

    private static readonly Lazy<Content> Loaded = new(() => TestContent.With(p =>
    {
        var joy = StringTable.Load(p, "text.joyalpha");
        return new Content(Names.Load(p), UqmFont.Load(p, "font.tiny"),
            JoystickAlphabet.Of(Enumerable.Range(0, joy.Count).Select(i => joy[i]).ToList()));
    }));

    private static readonly Lazy<StarMap> Stars = new(() => StarMap.Load(DataDir));

    // RACE_COLORS, by races.h's index: races.json's.
    private static readonly Lazy<List<Rgb?>> Colors = new(() => StoryRules.Load(DataDir).Fleets
        .Select(f => f.Color is { } c ? new Rgb(c.R, c.G, c.B) : (Rgb?)null).ToList());

    public static IEnumerable<object[]> Scenarios() =>
        Recorded.EnumerateArray().Select(s => new object[] { s.GetProperty("name").GetString()! });

    private static (short X, short Y) Point(JsonElement e)
    {
        var p = e.Ints();
        return ((short)p[0], (short)p[1]);
    }

    private static UqmCanvas NewCanvas()
    {
        var rect = Root.GetProperty("rects").GetProperty(Sheet).GetProperty("48").Ints();
        int count = Root.GetProperty("frames").GetProperty(Sheet).GetInt32();
        return new UqmCanvas(s => s == Sheet ? count : throw new InvalidOperationException(s),
            (s, i) => s == Sheet && i == StarMapDrawing.CursorFrame ? new URect(rect[0], rect[1], rect[2], rect[3])
                : throw new InvalidOperationException($"{s} {i}"),
            new Dictionary<string, int>());
    }

    // A drawing call as golden/starmap.c writes it; an oval's with its quarters shown (UqmDraw.Frame) after the clip.
    internal static string Json(UqmDraw d)
    {
        JsonArray call;
        switch (d.Kind)
        {
            case UqmDrawKind.Oval:
                call = new JsonArray("oval", d.X, d.Y, d.Width, d.Height, d.Count, d.Color.R, d.Color.G, d.Color.B);
                break;
            case UqmDrawKind.FilledOval:
                call = new JsonArray("foval", d.X, d.Y, d.Width, d.Height, d.Color.R, d.Color.G, d.Color.B);
                break;
            case UqmDrawKind.KeepExtra:
                return new JsonArray("k", d.X, d.Y, d.Width, d.Height).ToJsonString();
            case UqmDrawKind.FromExtra:
                return new JsonArray("x", d.X, d.Y, d.Width, d.Height).ToJsonString();
            default:
                return StarbaseScreensTests.Json(d);
        }
        foreach (int v in new[] { d.Clip.X, d.Clip.Y, d.Clip.W, d.Clip.H })
            call.Add(v);
        if (d.Kind == UqmDrawKind.Oval)
            call.Add(d.Frame);
        return call.ToJsonString();
    }

    // DrawOval's quarters shown for a recorded oval (its rectangle in the screen's pixels): oval.c's quad_visible
    // measures the rectangle in the space window's (the context's) coordinates, which OvalsTests check against UQM's.
    private static int Quarters(JsonArray oval) => Ovals.VisibleQuarters(new URect(
        oval[1]!.GetValue<int>() - UqmCanvas.SisOrgX, oval[2]!.GetValue<int>() - UqmCanvas.SisOrgY,
        oval[3]!.GetValue<int>(), oval[4]!.GetValue<int>()));

    // A step's recorded calls, each map's put back in its place (its clip added to each call, its stamps' sheet, an
    // oval's quarters shown).
    private static List<string> Expand(JsonElement step)
    {
        var calls = new List<string>();
        foreach (var c in step.EnumerateArray())
        {
            if (c[0].GetString() != "map")
            {
                calls.Add(JsonNode.Parse(c.GetRawText())!.ToJsonString());
                continue;
            }
            var map = Maps[c[1].GetInt32()];
            var clip = map.GetProperty("clip").Ints();
            foreach (var m in map.GetProperty("calls").EnumerateArray())
            {
                var call = (JsonArray)JsonNode.Parse(m.GetRawText())!;
                if (call[0]!.GetValue<string>() is "s" or "f")
                    call.Insert(1, Sheet);
                foreach (int v in clip)
                    call.Add(v);
                if (call[0]!.GetValue<string>() == "oval")
                    call.Add(Quarters(call));
                calls.Add(call.ToJsonString());
            }
        }
        return calls;
    }

    private static void Same(List<string> want, List<string> got, string where)
    {
        for (int i = 0; i < Math.Max(want.Count, got.Count); ++i)
            Assert.True(i < want.Count && i < got.Count && want[i] == got[i],
                $"{where}, call {i} of {want.Count} (the port's {got.Count}):\n UQM  {(i < want.Count ? want[i] : "(none)")}\n"
                + $" port {(i < got.Count ? got[i] : "(none)")}");
    }

    // The scenario's fleets as the known and actual spheres (none: no fleets).
    private static (KnownSphere[] Known, KnownSphere[] Actual) Fleets(JsonElement sc)
    {
        if (sc.GetProperty("fleets").ValueKind == JsonValueKind.Null)
            return (Array.Empty<KnownSphere>(), Array.Empty<KnownSphere>());
        var f = sc.GetProperty("fleets").EnumerateArray().Select(e => e.Ints()).ToList();
        return (f.Select(v => new KnownSphere(v[0], v[1], v[2])).ToArray(),
            f.Select(v => new KnownSphere(v[3], v[4], v[5])).ToArray());
    }

    /// <summary>The port draws each step as UQM does.</summary>
    [ContentTheory]
    [MemberData(nameof(Scenarios))]
    public void TheMapIsDrawnAsUqmDrawsIt(string name)
    {
        var sc = Scenario(name);
        var want = sc.GetProperty("draw").EnumerateArray().ToList();
        Assert.Equal(sc.GetProperty("steps").GetArrayLength(), want.Count);
        Replay(sc, NewCanvas(), (i, step, drawn) => Same(Expand(want[i]), drawn.Select(Json).ToList(),
            $"{name} step {i} ({step.GetProperty("kind").GetString()} {step.GetProperty("t")} {step.GetProperty("events")})"));
    }

    private static JsonElement Scenario(string name) =>
        Recorded.EnumerateArray().Single(s => s.GetProperty("name").GetString() == name);

    // The scenario's steps through the port's model and drawing, each step's calls handed to onStep.
    private static void Replay(JsonElement sc, UqmCanvas canvas, Action<int, JsonElement, List<UqmDraw>> onStep)
    {
        var c = Loaded.Value;
        var map = new StarMapScreen(Stars.Value, c.Names, c.Joy, StarMapText.MessageFits(c.Tiny))
        {
            Fuel = sc.GetProperty("fuel").GetInt64(),
        };
        var drawing = new StarMapDrawing(canvas, map, Stars.Value, Colors.Value, i => $"R{i}", c.Tiny);
        var ship = Point(sc.GetProperty("at"));
        (short X, short Y)? autopilot = sc.GetProperty("autopilot").ValueKind == JsonValueKind.Null
            ? null : Point(sc.GetProperty("autopilot"));
        bool quasi = sc.GetProperty("quasi").GetBoolean(), portal = sc.GetProperty("portal").GetBoolean();
        var (known, actual) = Fleets(sc);
        var ranges = sc.GetProperty("keys").EnumerateArray().Select(e => e.Ints()).ToList();
        var steps = sc.GetProperty("steps").EnumerateArray().ToList();
        for (int i = 0; i < steps.Count; ++i)
        {
            var step = steps[i];
            long t = step.GetProperty("t").GetInt64();
            ApplyEvents(map, step.GetProperty("events"));
            canvas.Drawn.Clear();
            switch (step.GetProperty("kind").GetString())
            {
                case "open":
                    map.Open(t, ship, autopilot, quasi, portal);
                    if (!quasi)
                    {
                        // UpdateMap's walk, its redraws drawn as it makes them; the known spheres are left at its end.
                        var walk = new SphereWalk(known, actual);
                        int n = 0;
                        while (walk.Next(() =>
                        {
                            ++n;
                            return ranges.Any(r => n >= r[0] && n <= r[1]);
                        }) is { } redraw)
                            drawing.Walk(redraw, walk.Known);
                        known = walk.Known.ToArray();
                    }
                    drawing.Spheres = known;
                    break;
                case "turn":
                    map.Step(t);
                    break;
                case "abort":
                    map.Close(t);
                    break;
            }
            drawing.Draw(map.Draws);
            if (!map.IsOpen)
                autopilot = map.Autopilot;
            onStep(i, step, canvas.Drawn);
        }
    }

    /// <summary>
    /// The map painted from the content: the recording's cursor frame is the
    /// content's, nothing is painted outside the space window, the spheres
    /// are there in their races' colours, and the cursor erased leaves the
    /// map as it was before the cursor was drawn.
    /// </summary>
    [ContentFact]
    public void TheMapIsPaintedInTheSpaceWindow()
    {
        TestContent.With(p =>
        {
            var sheets = new AnimationSheets(p);
            var maps = new ColorMaps();
            maps.Set(BinaryTable.Load(p, "colortable.main")[0]);
            var misc = SpriteSheet.Load(sheets, Sheet);
            Assert.Equal(Root.GetProperty("frames").GetProperty(Sheet).GetInt32(), misc.Count);
            var cursor = misc.Render(StarMapDrawing.CursorFrame, maps);
            Assert.Equal(Root.GetProperty("rects").GetProperty(Sheet).GetProperty("48").Ints(),
                new[] { -cursor.HotSpotX, -cursor.HotSpotY, cursor.Width, cursor.Height });
            var raster = new ScreenRaster((s, i) => misc.Render(i, maps), _ => Loaded.Value.Tiny);
            Replay(Scenario("spheres"), NewCanvas(), (i, step, drawn) =>
            {
                raster.Paint(drawn);
                if (i != 0)
                    return;
                // The first sphere (strength 150 at (2000, 3000)): its oval's rightmost point in the race's colour.
                var oval = drawn.First(d => d.Kind == UqmDrawKind.Oval);
                var color = Colors.Value[0]!.Value;
                int x = oval.X + (oval.Width >> 1) * 2, y = oval.Y + (oval.Height >> 1);
                int o = (y * ScreenRaster.Width + x) * 4;
                Assert.True((raster.Rgba[o], raster.Rgba[o + 1], raster.Rgba[o + 2]) == (color.R, color.G, color.B),
                    $"({x}, {y}) is ({raster.Rgba[o]}, {raster.Rgba[o + 1]}, {raster.Rgba[o + 2]}), not the sphere's {color}");
            });
            AssertOnlyInTheWindow(raster);

            // The cursor moved a pixel (no map drawn since the opening's): where it was is the map as kept.
            raster = new ScreenRaster((s, i) => misc.Render(i, maps), _ => Loaded.Value.Tiny);
            byte[]? kept = null;
            int erased = 0;
            Replay(Scenario("cursor-taps"), NewCanvas(), (i, step, drawn) =>
            {
                foreach (var d in drawn)
                {
                    if (d.Kind == UqmDrawKind.Clear)
                        kept = null;   // a map drawn again
                    raster.Paint(d);
                    if (d.Kind == UqmDrawKind.KeepExtra)
                        kept = (byte[])raster.Rgba.Clone();
                    if (d.Kind == UqmDrawKind.FromExtra && kept is not null)
                    {
                        ++erased;
                        for (int y = d.Y; y < d.Y + d.Height; ++y)
                        {
                            int o = (y * ScreenRaster.Width + d.X) * 4;
                            Assert.True(raster.Rgba.AsSpan(o, d.Width * 4).SequenceEqual(kept.AsSpan(o, d.Width * 4)),
                                $"step {i}: row {y} of the cursor's place not put back");
                        }
                    }
                }
            });
            Assert.True(erased > 0);
            AssertOnlyInTheWindow(raster);
            return 0;
        });
    }

    private static void AssertOnlyInTheWindow(ScreenRaster raster)
    {
            var win = new URect(UqmCanvas.SisOrgX, UqmCanvas.SisOrgY, UqmCanvas.SisScreenWidth, UqmCanvas.SisScreenHeight);
            for (int y = 0; y < ScreenRaster.Height; ++y)
                for (int x = 0; x < ScreenRaster.Width; ++x)
                    if (x < win.X || y < win.Y || x >= win.X + win.W || y >= win.Y + win.H)
                    {
                        int o = (y * ScreenRaster.Width + x) * 4;
                        Assert.True(raster.Rgba[o] == 0 && raster.Rgba[o + 1] == 0 && raster.Rgba[o + 2] == 0,
                            $"painted outside the space window at ({x}, {y})");
                    }
    }

    private static void ApplyEvents(StarMapScreen map, JsonElement events)
    {
        foreach (var ev in events.EnumerateArray().Select(e => e.GetString()!))
        {
            if (ev.StartsWith("t:", StringComparison.Ordinal))
                map.Input.Type(ev[2..]);
            else
            {
                var keys = MenuKeyBindings.Of(ev[1..]);
                if (ev[0] is '+' or '=')
                    map.Input.KeyDown(keys);
                if (ev[0] is '-' or '=')
                    map.Input.KeyUp(keys);
            }
        }
    }

    /// <summary>The recording has what the drawing does: each part of the map and each kind of call.</summary>
    [Fact]
    public void TheRecordingCoversTheDrawing()
    {
        var all = Recorded.EnumerateArray().ToList();
        var calls = all.SelectMany(s => s.GetProperty("draw").EnumerateArray()).SelectMany(Expand)
            .Select(c => JsonNode.Parse(c)!.AsArray()).ToList();
        string Kind(JsonArray c) => c[0]!.GetValue<string>();
        foreach (var kind in new[] { "c", "r", "s", "f", "p", "t", "oval", "foval", "k", "x" })
            Assert.Contains(calls, c => Kind(c) == kind);
        // Every zoom level's grid (a row 242 << zoom wide), the fuel circle a line, small and capped (wider than the
        // window), QuasiSpace's ground, the portal's star in both spaces, a white sphere, a clipped repair, a sphere's
        // label moved off an edge, and the flash's every level from 0 to 0x1A.
        foreach (int zoom in Enumerable.Range(0, 5))
            Assert.Contains(calls, c => Kind(c) == "r" && c[3]!.GetValue<int>() == 242 << zoom);
        Assert.Contains(calls, c => Kind(c) == "foval" && c[3]!.GetValue<int>() <= 1);
        Assert.Contains(calls, c => Kind(c) == "foval" && c[3]!.GetValue<int>() > 242 * 4);
        Assert.Contains(calls, c => Kind(c) == "c" && c[5]!.GetValue<int>() == 0 && c[6]!.GetValue<int>() > 0);
        Assert.Contains(calls, c => Kind(c) == "oval" && c[6]!.GetValue<int>() == 0xFF && c[7]!.GetValue<int>() == 0xFF
            && c[8]!.GetValue<int>() == 0xFF);
        Assert.Contains(calls, c => Kind(c) == "c" && c[3]!.GetValue<int>() < 242);
        var flashes = calls.Where(c => Kind(c) == "f").Select(c => c[5]!.GetValue<int>()).Distinct().Count();
        Assert.Equal(14, flashes);   // 0 to 0x1A by 2
        Assert.Contains(all, s => s.GetProperty("quasi").GetBoolean() && s.GetProperty("portal").GetBoolean());
        Assert.Contains(all, s => !s.GetProperty("quasi").GetBoolean() && s.GetProperty("portal").GetBoolean());
        // A walk with hyperspace's portal open (a fleet whose known sphere isn't where it is): the walk's redraws draw
        // the portal (review round 4).
        Assert.Contains(all, s => !s.GetProperty("quasi").GetBoolean() && s.GetProperty("portal").GetBoolean()
            && s.GetProperty("fleets").ValueKind == JsonValueKind.Array
            && s.GetProperty("fleets").EnumerateArray().Any(f => !f.EnumerateArray().Take(3).Select(v => v.GetInt32())
                .SequenceEqual(f.EnumerateArray().Skip(3).Select(v => v.GetInt32()))));
        Assert.Contains(all, s => s.GetProperty("fleets").ValueKind == JsonValueKind.Array
            && s.GetProperty("fleets").GetArrayLength() == 23);
        // Ovals over the window's edges: some with quarters left out, some whose quarters would differ if measured in
        // the screen's pixels rather than the space window's (so the comparison checks where the canvas measures them).
        var ovals = calls.Where(c => Kind(c) == "oval").ToList();
        Assert.Contains(ovals, c => c[^1]!.GetValue<int>() != Ovals.AllQuarters);
        Assert.Contains(ovals, c => c[^1]!.GetValue<int>() != Ovals.VisibleQuarters(new URect(
            c[1]!.GetValue<int>(), c[2]!.GetValue<int>(), c[3]!.GetValue<int>(), c[4]!.GetValue<int>())));
    }

    // ---------------------------------------------------------------- the world running on (rule 9)

    private const int Ox = UqmCanvas.SisOrgX, Oy = UqmCanvas.SisOrgY;

    // A map opened at the ship's place with its fuel and autopilot, drawn on a canvas of its own, and its first turn.
    /// <summary>
    /// The player's map in the game (stage 6b item 7, <see cref="PlayerStarMap"/>)
    /// painted (<see cref="StarMapDrawing.Paint"/>) draws what the walk and
    /// the map draw in a recorded scenario's opening (the replay's own
    /// order: the walk's redraws, each with the known spheres then, then the
    /// opening's map and the first turn), call for call.
    /// </summary>
    [ContentFact]
    public void ThePlayersMapPaintedDrawsTheWalkThenTheOpeningsMapAsTheReplayDoes()
    {
        var sc = Recorded.EnumerateArray().First(s => !s.GetProperty("quasi").GetBoolean()
            && s.GetProperty("keys").GetArrayLength() == 0 && Fleets(s) is var (k, a)
            && k.Zip(a).Any(p => p.First.Strength > 0 && p.First != p.Second));
        var c = Loaded.Value;
        var ship = Point(sc.GetProperty("at"));
        long fuel = sc.GetProperty("fuel").GetInt64();
        var (known, actual) = Fleets(sc);

        var played = NewCanvas();
        var map = new PlayerStarMap(new StarMapScreen(Stars.Value, c.Names, c.Joy, StarMapText.MessageFits(c.Tiny)));
        var drawing = new StarMapDrawing(played, map.Screen, Stars.Value, Colors.Value, i => $"R{i}", c.Tiny);
        var state = new StarMapState(ship, null, fuel, false, Array.Empty<StarMapTarget>());
        map.Open(state, false, new SphereWalk(known, actual), known);
        int frames = 0;
        while (map.Walking && frames++ < 1000)
        {
            map.Frame(state);
            drawing.Spheres = map.Spheres;
            drawing.Paint(map.TakePaints());
        }
        map.Frame(state);
        drawing.Spheres = map.Spheres;
        drawing.Paint(map.TakePaints());

        var replayed = NewCanvas();
        var screen = new StarMapScreen(Stars.Value, c.Names, c.Joy, StarMapText.MessageFits(c.Tiny)) { Fuel = fuel };
        var direct = new StarMapDrawing(replayed, screen, Stars.Value, Colors.Value, i => $"R{i}", c.Tiny);
        screen.Open(0, ship, null, false, false);
        var opening = screen.Draws.ToList();
        var walk = new SphereWalk(known, actual);
        while (walk.Frame(false) is { } redraw)
            direct.Walk(redraw, walk.Known);
        direct.Spheres = walk.Known;
        direct.Draw(opening);
        screen.Step(map.Clock.Now);
        direct.Draw(screen.Draws);

        Assert.True(frames > 1);
        Assert.Equal(replayed.Drawn.Select(Json), played.Drawn.Select(Json));
    }

    private static (StarMapScreen Map, StarMapDrawing Drawing, UqmCanvas Canvas) OpenLive((short X, short Y) ship, long fuel,
        (short X, short Y)? autopilot)
    {
        var c = Loaded.Value;
        var canvas = NewCanvas();
        var map = new StarMapScreen(Stars.Value, c.Names, c.Joy, StarMapText.MessageFits(c.Tiny)) { Fuel = fuel };
        var drawing = new StarMapDrawing(canvas, map, Stars.Value, Colors.Value, i => $"R{i}", c.Tiny);
        map.Open(0, ship, autopilot, false, false);
        drawing.Draw(map.Draws);
        map.Step(14);
        drawing.Draw(map.Draws);
        return (map, drawing, canvas);
    }

    // A turn 14 ticks on (a frame's), its drawings drawn; what the model asked for.
    private static List<StarMapDraw> Turn(StarMapScreen map, StarMapDrawing drawing, ref long t)
    {
        t += 14;
        map.Step(t);
        drawing.Draw(map.Draws);
        return map.Draws.ToList();
    }

    /// <summary>
    /// The ship moving while the map is open (rule 9): the flashing place
    /// follows it, and leaves no trail: the whole map is drawn again as the
    /// ship's pixel moves (taking the last flash away), the flash put back
    /// at once at the new place in its grey; the fuel circle's middle and
    /// the autopilot line's start are the ship's place as it is.
    /// </summary>
    [ContentFact]
    public void TheFlashTheFuelCircleAndTheLineFollowTheShip()
    {
        var (map, drawing, canvas) = OpenLive((5000, 5000), 2000, (7000, 3000));
        long t = 14;
        int flashes = 0, redraws = 0, levels = 0;
        // The last timed flash's grey (the first turn's) and its stamp's colour: what a put-back flash draws again.
        int level = map.Draws.Last(a => a.Kind == StarMapDrawKind.Flash).Level;
        var color = canvas.Drawn.Last(d => d.Kind == UqmDrawKind.FilledStamp).Color;
        for (int i = 0; i < 40; ++i)
        {
            map.ShipPlace = ((short)(map.ShipPlace.X + 100), map.ShipPlace.Y);
            canvas.Drawn.Clear();
            var asked = Turn(map, drawing, ref t);
            short sx = map.UniverseToDisplayX(map.ShipPlace.X), sy = map.UniverseToDisplayY(map.ShipPlace.Y);

            // The ship's pixel moved: the map first, then the flash at once.
            Assert.True(asked.Count >= 2 && asked[0].Kind == StarMapDrawKind.Map && asked[1].Kind == StarMapDrawKind.Flash,
                $"turn {i}: {string.Join(", ", asked.Select(a => a.Kind))}");
            ++redraws;
            Assert.Equal(map.ShipPlace, asked[0].Ship);
            Assert.All(asked.Where(a => a.Kind == StarMapDrawKind.Flash), f => Assert.Equal((sx, sy), (f.X, f.Y)));
            flashes += asked.Count(a => a.Kind == StarMapDrawKind.Flash);

            // The flash put back in the grey the last timed flash had, its stamp in that colour.
            Assert.Equal(level, asked[1].Level);
            var stamps = canvas.Drawn.Where(d => d.Kind == UqmDrawKind.FilledStamp).ToList();
            Assert.Equal(color, stamps[0].Color);
            Assert.Equal(Rgb.From15(level, level, level), stamps[0].Color);
            if (asked.Count > 2)
                ++levels;   // a timed flash too: its grey the next put-back's
            level = asked[^1].Level;
            color = stamps[^1].Color;

            // On the canvas: the window cleared before any flash, every flash at the ship's pixel now.
            int clear = canvas.Drawn.FindIndex(d => d.Kind == UqmDrawKind.Clear);
            int stamp = canvas.Drawn.FindIndex(d => d.Kind == UqmDrawKind.FilledStamp);
            Assert.True(clear >= 0 && clear < stamp, $"turn {i}: a flash before the map was drawn again");
            Assert.All(canvas.Drawn.Where(d => d.Kind == UqmDrawKind.FilledStamp),
                d => Assert.Equal((Ox + sx, Oy + sy), (d.X, d.Y)));

            // The fuel circle round the ship's pixel; the autopilot's line from it.
            var fuel = canvas.Drawn.Single(d => d.Kind == UqmDrawKind.FilledOval);
            Assert.Equal((Ox + sx, Oy + sy), (fuel.X + (fuel.Width >> 1), fuel.Y + (fuel.Height >> 1)));
            var line = canvas.Drawn.First(d => d.Kind == UqmDrawKind.Point);   // DrawAutoPilot's first point: a step on
            Assert.InRange(line.X - (Ox + sx), -1, 1);
            Assert.InRange(line.Y - (Oy + sy), -1, 1);
        }
        Assert.Equal(40, redraws);
        Assert.True(flashes > 40, $"{flashes} flashes");   // the puts-back and the flash's own every sixteenth of a second
        Assert.True(levels > 2, $"{levels} timed flashes");   // the grey put back changing as the flash steps

        // The ship still: nothing drawn but the flash, a sixteenth of a second apart, where it was.
        var still = Enumerable.Range(0, 12).SelectMany(_ => Turn(map, drawing, ref t)).ToList();
        Assert.All(still, d => Assert.Equal(StarMapDrawKind.Flash, d.Kind));
        Assert.InRange(still.Count, 2, 4);
    }

    /// <summary>
    /// The ship moving less than a pixel draws nothing again; the fuel
    /// burning draws the map again only when the circle's size on the
    /// display changes, and none once it's gone.
    /// </summary>
    [ContentFact]
    public void TheMapIsDrawnAgainWhenTheFuelCirclesSizeChanges()
    {
        var (map, drawing, canvas) = OpenLive((5000, 5000), 2000, null);
        long t = 14;
        StarMapDraw? Redraw()
        {
            canvas.Drawn.Clear();
            var asked = Turn(map, drawing, ref t);
            Assert.All(asked.Skip(1), a => Assert.Equal(StarMapDrawKind.Flash, a.Kind));
            return asked.Count > 0 && asked[0].Kind == StarMapDrawKind.Map ? asked[0] : null;
        }
        (int W, int H) Circle() => canvas.Drawn.Where(d => d.Kind == UqmDrawKind.FilledOval)
            .Select(d => (d.Width, d.Height)).Single();
        short W(long fuel) => (short)(map.UniverseToDisplayX(fuel << 1) - map.UniverseToDisplayX(0));
        short H(long fuel) => (short)(map.UniverseToDisplayY(fuel << 1) - map.UniverseToDisplayY(0));

        Assert.Null(Redraw());
        map.ShipPlace = ((short)(map.ShipPlace.X + 1), map.ShipPlace.Y);   // the same pixel
        Assert.Null(Redraw());
        // Burnt a hundredth at a time: the map again exactly where the circle's width or height changes.
        long was = map.Fuel;
        for (int i = 0; i < 60; ++i)
        {
            map.Fuel -= 1;
            bool changed = W(map.Fuel) != W(was) || H(map.Fuel) != H(was);
            var redraw = Redraw();
            Assert.Equal(changed, redraw is not null);
            if (redraw is { } r)
            {
                Assert.Equal(map.Fuel, r.Fuel);
                Assert.Equal((Math.Abs((int)W(map.Fuel)), Math.Abs((int)H(map.Fuel))), Circle());
                was = map.Fuel;
            }
        }
        Assert.NotEqual(2000, was);
        map.Fuel = 0;
        Assert.NotNull(Redraw());
        Assert.DoesNotContain(canvas.Drawn, d => d.Kind == UqmDrawKind.FilledOval);
        Assert.Null(Redraw());
    }

    /// <summary>
    /// The fuel circle's diameter is capped at four universes: fuel above the
    /// cap (more than 199.98 units) burning draws nothing again until the
    /// circle shrinks below it; in QuasiSpace, which has no fuel circle, fuel
    /// changing (it never burns there, but a player may give fuel or be
    /// given it) draws nothing again.
    /// </summary>
    [ContentFact]
    public void FuelAboveTheCapOrInQuasiSpaceDrawsNothingAgain()
    {
        long cap = StarMapScreen.MaxFuelDiameter >> 1;   // 19,998 hundredths
        var (map, drawing, canvas) = OpenLive((5000, 5000), cap + 2000, null);
        long t = 14;
        for (int i = 0; i < 20; ++i)
        {
            map.Fuel -= 100;
            Assert.All(Turn(map, drawing, ref t), a => Assert.Equal(StarMapDrawKind.Flash, a.Kind));
        }
        Assert.Equal(cap, map.Fuel);
        map.Fuel = cap / 2;   // below the cap: the circle shrinks
        Assert.Equal(StarMapDrawKind.Map, Turn(map, drawing, ref t)[0].Kind);

        var c = Loaded.Value;
        map = new StarMapScreen(Stars.Value, c.Names, c.Joy, StarMapText.MessageFits(c.Tiny)) { Fuel = 2000 };
        drawing = new StarMapDrawing(canvas, map, Stars.Value, Colors.Value, i => $"R{i}", c.Tiny);
        map.Open(0, (5000, 5000), null, true, false);
        drawing.Draw(map.Draws);
        t = 0;
        for (int i = 0; i < 20; ++i)
        {
            map.Fuel -= 50;
            Assert.All(Turn(map, drawing, ref t), a => Assert.Equal(StarMapDrawKind.Flash, a.Kind));
        }
        map.Fuel = 0;
        Assert.All(Turn(map, drawing, ref t), a => Assert.Equal(StarMapDrawKind.Flash, a.Kind));
    }

    /// <summary>
    /// A flash is put back only if one was drawn since the map opened: the
    /// ship moved before the first turn draws the map and that turn's own
    /// flash, and moved on a map opened again before the next flash is due
    /// (a sixteenth of a second after the last) draws the map alone.
    /// </summary>
    [ContentFact]
    public void NoFlashIsPutBackBeforeOneIsDrawn()
    {
        var c = Loaded.Value;
        var canvas = NewCanvas();
        var map = new StarMapScreen(Stars.Value, c.Names, c.Joy, StarMapText.MessageFits(c.Tiny)) { Fuel = 2000 };
        var drawing = new StarMapDrawing(canvas, map, Stars.Value, Colors.Value, i => $"R{i}", c.Tiny);
        map.Open(0, (5000, 5000), null, false, false);
        drawing.Draw(map.Draws);
        map.ShipPlace = (5500, 5000);
        map.Step(14);
        drawing.Draw(map.Draws);
        Assert.Equal(new[] { StarMapDrawKind.Map, StarMapDrawKind.Flash }, map.Draws.Select(a => a.Kind));

        // Closed and opened again at once: the next flash is a sixteenth of a second after the first turn's.
        Assert.Equal(StarMapStep.Closed, map.Close(14) & StarMapStep.Closed);
        long t = map.WakeAt;
        Assert.True(t < 14 + MenuInput.OneSecond / 16, $"reopened at {t}");
        map.Open(t, (5500, 5000), null, false, false);
        drawing.Draw(map.Draws);
        map.ShipPlace = (6000, 5000);
        map.Step(t);
        drawing.Draw(map.Draws);
        Assert.Equal(new[] { StarMapDrawKind.Map }, map.Draws.Select(a => a.Kind));
        // The flash once it's due, and put back when the ship moves after it.
        while (!map.Draws.Any(a => a.Kind == StarMapDrawKind.Flash))
            Turn(map, drawing, ref t);
        map.ShipPlace = (6500, 5000);
        var asked = Turn(map, drawing, ref t);
        Assert.Equal(StarMapDrawKind.Map, asked[0].Kind);
        Assert.Equal(StarMapDrawKind.Flash, asked[1].Kind);
    }

    /// <summary>
    /// The autopilot changed or cleared while the map is open (the host's,
    /// rule 10): the map is drawn again, the line to the new point or none.
    /// </summary>
    [ContentFact]
    public void TheMapIsDrawnAgainWhenTheAutopilotChanges()
    {
        var (map, drawing, canvas) = OpenLive((5000, 5000), 0, (7000, 3000));
        long t = 14;
        Assert.DoesNotContain(Turn(map, drawing, ref t), a => a.Kind == StarMapDrawKind.Map);
        map.Autopilot = null;
        canvas.Drawn.Clear();
        var asked = Turn(map, drawing, ref t);
        Assert.Equal(StarMapDrawKind.Map, asked[0].Kind);
        Assert.Null(asked[0].Autopilot);
        Assert.DoesNotContain(canvas.Drawn, d => d.Kind == UqmDrawKind.Point);
        Assert.DoesNotContain(Turn(map, drawing, ref t), a => a.Kind == StarMapDrawKind.Map);
        map.Autopilot = (3000, 8000);
        canvas.Drawn.Clear();
        asked = Turn(map, drawing, ref t);
        Assert.Equal(StarMapDrawKind.Map, asked[0].Kind);
        Assert.Equal(((short)3000, (short)8000), asked[0].Autopilot);
        Assert.Contains(canvas.Drawn, d => d.Kind == UqmDrawKind.Point);
        // A point a pixel's the same: nothing again.
        map.Autopilot = (3001, 8000);
        Assert.DoesNotContain(Turn(map, drawing, ref t), a => a.Kind == StarMapDrawKind.Map);
    }

    /// <summary>
    /// The Arilou's portal opening or closing while the map is open (the
    /// world's ARILOU_SPACE, rule 9): the whole map once at the next turn,
    /// the portal's star drawn or not, and nothing more while it stays as
    /// it is; each drawing draws the portal as it was asked for.
    /// </summary>
    [ContentFact]
    public void TheMapIsDrawnAgainWhenThePortalOpensOrCloses()
    {
        var (map, drawing, canvas) = OpenLive((5000, 5000), 2000, null);
        long t = 14;
        (int X, int Y) portal = (Ox + map.UniverseToDisplayX(StarMap.ArilouPortalX),
            Oy + map.UniverseToDisplayY(StarMap.ArilouPortalY));
        int Stamps() => canvas.Drawn.Count(d => d.Kind == UqmDrawKind.Stamp && (d.X, d.Y) == portal);
        // The stamps at the portal's pixel with it closed (a star's may land there too).
        canvas.Drawn.Clear();
        drawing.Draw(new StarMapDraw(StarMapDrawKind.Map, map.Zoom, map.Origin, null, map.ShipPlace, 0, 0, Fuel: map.Fuel));
        int without = Stamps();

        for (int round = 0; round < 2; ++round)
        {
            bool open = round == 0;
            Assert.Empty(Enumerable.Range(0, 6).SelectMany(_ => Turn(map, drawing, ref t)).Where(a => a.Kind == StarMapDrawKind.Map));
            map.PortalOpen = open;
            canvas.Drawn.Clear();
            var asked = Turn(map, drawing, ref t);
            Assert.Equal(StarMapDrawKind.Map, asked[0].Kind);
            Assert.Single(asked, a => a.Kind == StarMapDrawKind.Map);
            Assert.Equal(open, asked[0].Portal);
            Assert.Equal(open ? without + 1 : without, Stamps());
            // Nothing more while it stays.
            Assert.Empty(Enumerable.Range(0, 6).SelectMany(_ => Turn(map, drawing, ref t)).Where(a => a.Kind == StarMapDrawKind.Map));
            // The drawing draws the portal as it was asked for, whatever the model has since.
            map.PortalOpen = !open;
            canvas.Drawn.Clear();
            drawing.Draw(asked[0]);
            Assert.Equal(open ? without + 1 : without, Stamps());
            map.PortalOpen = open;
        }
    }

    /// <summary>
    /// The cursor's and the flash's drawings set the space window's context
    /// themselves: drawn after another context was left current (the status
    /// area's, say), they land where they would have.
    /// </summary>
    [ContentFact]
    public void TheCursorAndTheFlashDrawInTheSpaceWindowWhateverTheContext()
    {
        var c = Loaded.Value;
        List<UqmDraw> Drawn(bool statusLeft)
        {
            var canvas = NewCanvas();
            var map = new StarMapScreen(Stars.Value, c.Names, c.Joy, StarMapText.MessageFits(c.Tiny));
            var drawing = new StarMapDrawing(canvas, map, Stars.Value, Colors.Value, i => $"R{i}", c.Tiny);
            map.Open(0, (5000, 5000), null, false, false);
            drawing.Draw(map.Draws);
            map.Step(14);
            drawing.Draw(map.Draws);
            canvas.Drawn.Clear();
            if (statusLeft)
                canvas.SetContext(canvas.Status);
            map.Input.KeyDown(MenuKeys.Right);
            map.Step(100);
            Assert.Contains(map.Draws, d => d.Kind == StarMapDrawKind.Cursor);
            drawing.Draw(map.Draws);
            map.Input.KeyUp(MenuKeys.Right);
            return canvas.Drawn.ToList();
        }
        var want = Drawn(false);
        Assert.Contains(want, d => d.Kind == UqmDrawKind.FromExtra);
        Assert.Contains(want, d => d.Kind == UqmDrawKind.Stamp);
        Assert.Equal(want.Select(Json), Drawn(true).Select(Json));
    }

    /// <summary>
    /// The extra screen keeps the map under the cursor: a cursor erased is
    /// the map put back as it was kept, the rest of the screen left.
    /// </summary>
    [Fact]
    public void TheExtraScreenPutsBackWhatItKept()
    {
        var raster = new ScreenRaster((s, i) => throw new InvalidOperationException(), f => throw new InvalidOperationException());
        var all = new URect(0, 0, ScreenRaster.Width, ScreenRaster.Height);
        byte[] Pixel(int x, int y) => raster.Rgba.Skip((y * ScreenRaster.Width + x) * 4).Take(3).ToArray();
        raster.Paint(new UqmDraw(UqmDrawKind.Rect, 10, 10, 20, 20, new Rgb(200, 0, 0), Clip: all));
        raster.Paint(new UqmDraw(UqmDrawKind.KeepExtra, 0, 0, 40, 40, Clip: all));
        raster.Paint(new UqmDraw(UqmDrawKind.Rect, 0, 0, 40, 40, new Rgb(0, 200, 0), Clip: all));
        raster.Paint(new UqmDraw(UqmDrawKind.FromExtra, 12, 12, 4, 4, Clip: all));
        Assert.Equal(new byte[] { 200, 0, 0 }, Pixel(12, 12));
        Assert.Equal(new byte[] { 200, 0, 0 }, Pixel(15, 15));
        Assert.Equal(new byte[] { 0, 200, 0 }, Pixel(16, 16));
        Assert.Equal(new byte[] { 0, 200, 0 }, Pixel(11, 12));
    }
}
