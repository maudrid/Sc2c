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

    // A drawing call as golden/starmap.c writes it.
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
        return call.ToJsonString();
    }

    // A step's recorded calls, each map's put back in its place (its clip added to each call, its stamps' sheet).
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
        var map = new StarMapScreen(Stars.Value, c.Names, c.Joy, StarMapText.MessageFits(c.Tiny));
        var drawing = new StarMapDrawing(canvas, map, Stars.Value, Colors.Value, i => $"R{i}", c.Tiny)
        {
            Fuel = sc.GetProperty("fuel").GetInt64(),
        };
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
        Assert.Contains(all, s => s.GetProperty("fleets").ValueKind == JsonValueKind.Array
            && s.GetProperty("fleets").GetArrayLength() == 23);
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
