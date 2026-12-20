// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using System.Text.Json;
using Crateris.Core.Systems;
using Crateris.Presentation;
using Xunit;

namespace Crateris.Core.Tests;

/// <summary>
/// The ovals (docs/plans/stage-6.md, 6b item 5: planets/oval.c's DrawOval
/// and DrawFilledOval, ported as <see cref="Ovals"/>) against UQM's own
/// (tests/golden/ovals.json, recorded by golden/ovals.c running oval.c
/// with clipline.c): each case's primitives (points, a row's rectangles,
/// or a line) are UQM's, in UQM's order, the quarters shown found as
/// _clip_line finds them; and the painter puts each primitive's pixels on
/// the screen within the clip rectangle.
/// </summary>
[Trait("Topic", "drawing")]
public class OvalsTests
{
    private static readonly JsonElement Recorded = Golden.Load("ovals").GetProperty("cases");

    private static List<OvalPrim> Port(JsonElement c)
    {
        var r = c.GetProperty("rect").Ints();
        var rect = new URect(r[0], r[1], r[2], r[3]);
        return c.GetProperty("kind").GetString() == "o"
            ? Ovals.Outline(rect, c.GetProperty("off").GetInt32(), Ovals.VisibleQuarters(rect))
            : Ovals.Filled(rect);
    }

    private static string Key(OvalPrim p) => p.Kind switch
    {
        OvalPrimKind.Point => $"p {p.X} {p.Y};",
        OvalPrimKind.Rect => $"r {p.X} {p.Y} {p.B} {p.C};",
        _ => $"l {p.X} {p.Y} {p.B} {p.C};",
    };

    private static string Key(JsonElement p)
    {
        var v = p.EnumerateArray().Skip(1).Select(e => e.GetInt32());
        return $"{p[0].GetString()} {string.Join(" ", v)};";
    }

    [Fact]
    public void TheOvalsAreUqms()
    {
        int n = 0;
        foreach (var c in Recorded.EnumerateArray())
        {
            var got = Port(c);
            string at = $"case {n++} ({c.GetProperty("kind").GetString()} {c.GetProperty("rect")} off {c.GetProperty("off")})";
            Assert.True(c.GetProperty("count").GetInt32() == got.Count, $"{at}: {got.Count} primitives, UQM's {c.GetProperty("count")}");
            if (c.TryGetProperty("prims", out var prims))
            {
                var want = prims.EnumerateArray().Select(Key).ToList();
                for (int i = 0; i < want.Count; ++i)
                    Assert.True(want[i] == Key(got[i]), $"{at}, primitive {i}: {Key(got[i])} UQM's {want[i]}");
            }
            else
            {
                string hash = Golden.Sha256(Encoding.UTF8.GetBytes(string.Concat(got.Select(Key))));
                Assert.True(c.GetProperty("sha256").GetString() == hash, $"{at}: the primitives' hash");
            }
        }
    }

    [Fact]
    public void TheRecordingCoversTheOvals()
    {
        var all = Recorded.EnumerateArray().ToList();
        Assert.True(all.Count > 400);
        // Lines, nothing shown (off the window), some quarters only, every off from 0 to 3, hashed big ones.
        Assert.Contains(all, c => c.TryGetProperty("prims", out var p) && p.GetArrayLength() == 1 && p[0][0].GetString() == "l");
        Assert.Contains(all, c => c.GetProperty("kind").GetString() == "o" && c.GetProperty("count").GetInt32() == 0);
        foreach (int off in Enumerable.Range(0, 4))
            Assert.Contains(all, c => c.GetProperty("off").GetInt32() == off);
        Assert.Contains(all, c => c.TryGetProperty("sha256", out _));
        var quarters = all.Where(c => c.GetProperty("kind").GetString() == "o").Select(c =>
        {
            var r = c.GetProperty("rect").Ints();
            return Ovals.VisibleQuarters(new URect(r[0], r[1], r[2], r[3]));
        }).Distinct().ToList();
        Assert.True(quarters.Count >= 10, $"{quarters.Count} sets of quarters");
    }

    /// <summary>The painter puts an oval's primitives' pixels within the clip rectangle, in the oval's colour.</summary>
    [Fact]
    public void TheOvalIsPaintedAsItsPrimitives()
    {
        var clip = new URect(7, 10, 242, 227);
        var red = new Rgb(250, 10, 10);
        foreach (var (kind, rect) in new[]
                 {
                     (UqmDrawKind.Oval, new URect(20, 30, 61, 40)), (UqmDrawKind.FilledOval, new URect(20, 30, 61, 40)),
                     (UqmDrawKind.Oval, new URect(-30, -20, 100, 90)), (UqmDrawKind.FilledOval, new URect(200, 200, 100, 60)),
                     (UqmDrawKind.Oval, new URect(50, 60, 1, 30)),
                 })
        {
            var raster = new ScreenRaster((s, i) => throw new InvalidOperationException(), f => throw new InvalidOperationException());
            var window = new URect(rect.X - clip.X, rect.Y - clip.Y, rect.W, rect.H);
            raster.Paint(new UqmDraw(kind, rect.X, rect.Y, rect.W, rect.H, red, Count: 0,
                Frame: Ovals.VisibleQuarters(window), Clip: clip));
            var want = new HashSet<(int, int)>();
            var prims = kind == UqmDrawKind.Oval ? Ovals.Outline(rect, 0, Ovals.VisibleQuarters(window)) : Ovals.Filled(rect);
            foreach (var p in prims)
            {
                if (p.Kind == OvalPrimKind.Point)
                    want.Add((p.X, p.Y));
                else if (p.Kind == OvalPrimKind.Rect)
                    for (int x = p.X; x < p.X + p.B; ++x)
                        want.Add((x, p.Y));
                else
                    for (int y = p.Y; y <= p.C; ++y)
                        want.Add((p.X, y));   // the cases' lines are upright
            }
            want.RemoveWhere(q => q.Item1 < clip.X || q.Item2 < clip.Y || q.Item1 >= clip.X + clip.W || q.Item2 >= clip.Y + clip.H);
            var got = new HashSet<(int, int)>();
            for (int y = 0; y < ScreenRaster.Height; ++y)
                for (int x = 0; x < ScreenRaster.Width; ++x)
                    if (raster.Rgba[(y * ScreenRaster.Width + x) * 4] == red.R)
                        got.Add((x, y));
            Assert.True(want.SetEquals(got), $"{kind} {rect}: {got.Count} pixels painted, {want.Count} the primitives'");
            Assert.NotEmpty(got);
        }
    }
}
