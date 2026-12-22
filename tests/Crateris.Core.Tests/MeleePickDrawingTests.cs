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
using Crateris.Core.Melee;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// Super Melee's picks' and game over's drawing (stage 6d item 5) against
/// UQM's own, call for call, in every turn of tests/golden/melee-pick.json.
/// UQM keeps a picture of each side's box, drawing a cross and the new value
/// on it as a ship dies, and stamps it; the port draws the box in place,
/// whole: the same calls but for the values written over and the crosses'
/// order. Painted with the content's pictures the two are the same.
/// </summary>
[Trait("Topic", "melee")]
public sealed class MeleePickDrawingTests
{
    private static readonly JsonElement Recorded = PickReplay.Recorded;
    private static readonly JsonArray[] Calls = Arrays(Recorded.GetProperty("calls")), Boxed = Arrays(Recorded.GetProperty("boxed"));
    private static readonly int[][] Groups = Recorded.GetProperty("groups").EnumerateArray().Select(g => g.Ints()).ToArray();
    private static readonly Dictionary<string, int> Leading = new() { ["starcon"] = 11, ["tiny"] = 10 };

    private static JsonArray[] Arrays(JsonElement calls) => calls.EnumerateArray().Select(c => JsonNode.Parse(c.GetRawText())!.AsArray()).ToArray();

    private static int[] Ints(JsonArray call, int from, int count) => call.Skip(from).Take(count).Select(v => v!.GetValue<int>()).ToArray();

    // Each ship's icons as the recorder names them.
    private static readonly Dictionary<string, string> Icons =
        MeleeShips.All.ToDictionary(s => MeleeSetupScreenTests.Ships[s.Id()].Graphics.Icons!, s => $"icons:{(int)s}");
    private static readonly Dictionary<string, string> Sheets = Icons.ToDictionary(i => i.Value, i => i.Key);

    private static IEnumerable<JsonArray> Uqms(int[] draw) =>
        draw.SelectMany(i => i >= 0 ? new[] { i } : Groups[-1 - i]).Select(i => Calls[i]);

    // ------------------------------------------------------------ call for call

    // A flash's calls as the recorder has them, but that what it puts back is drawn as it is when dim.
    private static string Words(UqmDraw d)
    {
        if (d.Kind is UqmDrawKind.Save or UqmDrawKind.KeepFlash or UqmDrawKind.Restore)
            return new JsonArray(d.Kind == UqmDrawKind.Restore ? "restore" : "save", d.X, d.Y, d.Width, d.Height,
                d.Clip.X, d.Clip.Y, d.Clip.W, d.Clip.H).ToJsonString();
        if (d.Kind == UqmDrawKind.Flash)
            return new JsonArray("flash", d.X, d.Y, d.Width, d.Height, d.Count, d.Clip.X, d.Clip.Y, d.Clip.W, d.Clip.H).ToJsonString();
        var call = JsonNode.Parse(StarbaseScreensTests.Json(d with { Sheet = Icons.GetValueOrDefault(d.Sheet, d.Sheet) }))!.AsArray();
        if (d.Kind == UqmDrawKind.Text)
        {
            Assert.Equal(-1, d.Effect);
            call.RemoveAt(10);
            if (d.Count >= d.Text.EnumerateRunes().Count())
                call[5] = -1;   // all of it, as the recorder has it
        }
        return call.ToJsonString();
    }

    /// <summary>UQM's calls as the port has them: a box's own in place on the screen and clipped to it, the last value alone, the crosses by slot.</summary>
    private static List<string> InPlace(IEnumerable<JsonArray> calls)
    {
        var words = new List<string>();
        foreach (var call in calls)
        {
            string kind = call[0]!.GetValue<string>();
            if (kind == "restore" && call[3]!.GetValue<int>() == 18)
            {
                var at = Ints(call, 1, 8);
                words.Add(new JsonArray("flash", at[0], at[1], at[2], at[3], UqmFlash.Whole, at[4], at[5], at[6], at[7]).ToJsonString());
                continue;
            }
            if (kind != "box")
            {
                words.Add(call.ToJsonString());
                continue;
            }
            var (x, y) = (call[2]!.GetValue<int>(), call[3]!.GetValue<int>());
            Assert.Equal(new[] { 0, 0, UqmCanvas.SpaceWidth, UqmCanvas.ScreenHeight }, Ints(call, 4, 4));
            var own = call[8]!.AsArray().Select(i => Boxed[i!.GetValue<int>()]).ToList();
            bool Cross(JsonArray c) => c[1]!.ToString() == MeleePickDrawing.StatusSheet;
            int erase = own.FindIndex(c => c[0]!.ToString() == "r" && c[1]!.GetValue<int>() == 127);   // the first value's room, then the value
            var drawn = own.Take(erase)
                .Concat(own.Where(Cross).OrderBy(c => c[4]!.GetValue<int>()).ThenBy(c => c[3]!.GetValue<int>()))
                .Concat(own.Where(c => !Cross(c)).TakeLast(2));
            Assert.All(own.Skip(erase).Where(c => !Cross(c)).Chunk(2), pair =>
                Assert.Equal((own[erase].ToJsonString(), "t", 145), (pair[0].ToJsonString(), pair[1][0]!.ToString(), pair[1][2]!.GetValue<int>())));
            words.Add(new JsonArray("r", x, y, 149, 55, 0, 0, 0, x, y, 149, 55).ToJsonString());   // UQM's picture before anything's drawn on it
            foreach (var c in drawn)
            {
                var moved = c.DeepClone().AsArray();
                int place = moved[0]!.ToString() switch { "r" => 1, "t" => 2, _ => 3 };
                moved[place] = moved[place]!.GetValue<int>() + x;
                moved[place + 1] = moved[place + 1]!.GetValue<int>() + y;
                foreach (var (from, value) in new[] { (4, x), (3, y), (2, 149), (1, 55) })
                    moved[moved.Count - from] = value;
                words.Add(moved.ToJsonString());
            }
        }
        return words;
    }

    public static IEnumerable<object[]> Runs() => PickReplay.Names();

    [Theory]
    [MemberData(nameof(Runs))]
    public void EachTurnDrawsWhatUqmsDoes(string name)
    {
        var run = new PickReplay(name);
        var view = new MeleePickDrawing(new UqmCanvas(_ => 4, (_, _) => default, Leading), run.Screen, MeleeSetupScreenTests.Ships,
            StarbaseScreensTests.Placeholder);
        while (run.Next(out var row, out string where))
        {
            var want = InPlace(Uqms(row.Draw));
            var got = view.Drawn.Select(Words).ToList();
            view.Drawn.Clear();
            for (int i = 0; i < Math.Max(want.Count, got.Count); ++i)
                Assert.True(i < want.Count && i < got.Count && want[i] == got[i],
                    $"{where}, call {i} of {want.Count}:\n UQM  {(i < want.Count ? want[i] : "(none)")}\n port {(i < got.Count ? got[i] : "(none)")}");
        }
    }

    // ------------------------------------------------------------ painted

    private sealed class Pictures
    {
        private readonly Dictionary<string, SpriteSheet> _sheets = new();
        private readonly Func<string, SpriteSheet> _load;
        private readonly ColorMaps _maps = new();
        private readonly Dictionary<string, UqmFont> _fonts;
        public readonly GameStrings Strings;

        public Pictures(ContentPackage p)
        {
            var animations = new AnimationSheets(p);
            _load = s => SpriteSheet.Load(animations, s);
            _maps.Set(BinaryTable.Load(p, "colortable.main")[0]);
            Strings = GameStrings.Load(p);
            _fonts = new[] { "starcon", "tiny" }.ToDictionary(f => f, f => UqmFont.Load(p, "font." + f));
        }

        private SpriteSheet Sheet(string s) => _sheets.TryGetValue(s, out var sheet) ? sheet : _sheets[s] = _load(s);

        public ScreenRaster Raster() => new((s, i) => Sheet(s).Render(i, _maps), f => _fonts[f]);

        public UqmCanvas Canvas() => new(s => Sheet(s).Count, (s, i) =>
        {
            var f = Sheet(s).Render(i, _maps);
            return new URect(-f.HotSpotX, -f.HotSpotY, f.Width, f.Height);
        }, _fonts.ToDictionary(f => f.Key, f => f.Value.Leading));
    }

    // A recorded call as the canvas's.
    private static UqmDraw Call(JsonArray c, GameStrings strings)
    {
        var clip = Ints(c, c.Count - 4, 4);
        var at = new URect(clip[0], clip[1], clip[2], clip[3]);
        int N(int i) => c[i]!.GetValue<int>();
        Rgb Color(int i) => new((byte)N(i), (byte)N(i + 1), (byte)N(i + 2));
        string text = c.Count > 6 && c[6] is JsonValue v && v.TryGetValue(out string? t) ? t : "";
        if (text.StartsWith("{gs:", StringComparison.Ordinal))
            text = strings[int.Parse(text[4..^1], System.Globalization.CultureInfo.InvariantCulture)];
        return c[0]!.ToString() switch
        {
            "c" => new UqmDraw(UqmDrawKind.Clear, N(1), N(2), N(3), N(4), Color(5), Clip: at),
            "r" => new UqmDraw(UqmDrawKind.Rect, N(1), N(2), N(3), N(4), Color(5), Clip: at),
            "s" => new UqmDraw(UqmDrawKind.Stamp, N(3), N(4), Sheet: Sheets.GetValueOrDefault(c[1]!.ToString(), c[1]!.ToString()), Frame: N(2), Clip: at),
            "t" => new UqmDraw(UqmDrawKind.Text, N(2), N(3), Color: Color(7), Font: c[1]!.ToString(), Align: (TextAlign)N(4), Text: text,
                Count: text.Length, Clip: at),
            "flash" => new UqmDraw(UqmDrawKind.Flash, N(1), N(2), N(3), N(4), Count: N(5), Clip: at),
            "save" when N(3) == 18 => new UqmDraw(UqmDrawKind.KeepFlash, N(1), N(2), N(3), N(4), Clip: at),
            "restore" when N(3) == 18 => new UqmDraw(UqmDrawKind.Flash, N(1), N(2), N(3), N(4), Count: UqmFlash.Whole, Clip: at),
            "save" => new UqmDraw(UqmDrawKind.Save, N(1), N(2), N(3), N(4), Clip: at),
            "restore" => new UqmDraw(UqmDrawKind.Restore, N(1), N(2), N(3), N(4), Clip: at),
            var other => throw new InvalidDataException(other),
        };
    }

    /// <summary>
    /// UQM's calls and the port's painted side by side over the same battle
    /// (noise): UQM's box drawn call by call on its own picture, as it
    /// changed, then copied to the screen.
    /// </summary>
    [ContentTheory]
    [InlineData("refused slots")]
    [InlineData("a player elsewhere above")]
    [InlineData("F10 at the end")]
    [InlineData("long names")]
    [InlineData("walk 602")]
    [InlineData("walk 612 with a computer")]
    public void PaintedItIsUqms(string name) => TestContent.With(p =>
    {
        var pictures = new Pictures(p);
        var run = new PickReplay(name);
        var view = new MeleePickDrawing(pictures.Canvas(), run.Screen, MeleeSetupScreenTests.Ships, i => pictures.Strings[i]);
        ScreenRaster uqms = pictures.Raster(), ports = pictures.Raster();
        var random = new Random(5);
        int changed = 0;
        while (run.Next(out var row, out string where))
        {
            foreach (var call in Uqms(row.Draw))
            {
                if (call[0]!.ToString() != "box")
                {
                    uqms.Paint(new[] { Call(call, pictures.Strings) });
                    continue;
                }
                var box = pictures.Raster();
                box.Paint(call[8]!.AsArray().Select(i => Call(Boxed[i!.GetValue<int>()], pictures.Strings)).ToList());
                var (x, y) = (call[2]!.GetValue<int>(), call[3]!.GetValue<int>());
                for (int row_ = 0; row_ < 55; ++row_)
                    for (int c = 0; c < 149 * 4; ++c)
                        if (c % 4 != 3)
                            uqms.Rgba[((y + row_) * ScreenRaster.Width + x) * 4 + c] = box.Rgba[row_ * ScreenRaster.Width * 4 + c];
            }
            if (view.Drawn.Count > 0)
            {
                ports.Paint(view.Drawn);
                view.Drawn.Clear();
                Assert.True(uqms.Rgba.AsSpan().SequenceEqual(ports.Rgba), where);
                ++changed;
            }
            if (row.State == "battle")
            {
                random.NextBytes(uqms.Rgba);
                uqms.Rgba.CopyTo(ports.Rgba, 0);
            }
        }
        Assert.True(uqms.Rgba.AsSpan().SequenceEqual(ports.Rgba));
        Assert.True(changed > 10, $"{changed} turns drew");
    });

    [Fact]
    public void AFlashIsWhatWasThereHalfAgainAsBrightAndPutsItBack()
    {
        var raster = new ScreenRaster((_, _) => throw new InvalidOperationException(), _ => throw new InvalidOperationException());
        var c = new UqmCanvas(_ => 0, (_, _) => default, Leading);
        c.SetContext(c.Screen);
        void Paint()
        {
            raster.Paint(c.Drawn);
            c.Drawn.Clear();
        }
        (int R, int G, int B) At(int x, int y)
        {
            int i = (y * ScreenRaster.Width + x) * 4;
            Assert.Equal(255, raster.Rgba[i + 3]);
            return (raster.Rgba[i], raster.Rgba[i + 1], raster.Rgba[i + 2]);
        }
        c.SetForeground(new Rgb(100, 200, 3));
        c.FillRect(new URect(0, 0, 40, 40));
        // Two at once, each with its own rectangle kept.
        var one = new UqmFlash(c, 2, 3, 2, 0, 52, 0, 52);
        var other = new UqmFlash(c, 2, 3, 2, 420, 0, 420, 0);
        one.Start(new URect(10, 10, 10, 10), 1000);
        Assert.Equal(UqmDrawKind.KeepFlash, c.Drawn[^1].Kind);   // as it was: nothing to draw
        one.Process(1000);
        Paint();
        var lit = (149, 255, 4);   // times 382, over 256; at most 255
        Assert.Equal((lit, lit, (100, 200, 3), (100, 200, 3)), (At(10, 10), At(19, 19), At(9, 10), At(20, 19)));
        one.Process(1051);
        Assert.Empty(c.Drawn);
        one.Process(1052);
        Paint();
        Assert.Equal((100, 200, 3), At(10, 10));
        other.Start(new URect(30, 30, 5, 5), 1052);
        other.Process(1052);
        other.Process(1052 + 210);   // half faded
        one.Move(new URect(12, 10, 10, 10), 1060);
        one.Process(1104);
        Paint();
        Assert.Equal(((100, 200, 3), lit, (124, 248, 3)), (At(11, 10), At(21, 10), At(34, 34)));   // 318 over 256
        one.End();
        other.End();
        Paint();
        Assert.All(new[] { (12, 10), (21, 19), (30, 30), (34, 34) }, at => Assert.Equal((100, 200, 3), At(at.Item1, at.Item2)));
        Assert.Throws<ArgumentException>(() => new UqmFlash(c, 2, 3, 2, 0, 0, 0, 0));
    }

    [Fact]
    public void TheCursorsLightsAreOnTheirBoxesSlots()
    {
        foreach (int side in new[] { MeleeBattle.Bottom, MeleeBattle.Top })
        {
            var box = MeleePickDrawing.BoxOf(side);
            Assert.Equal(new URect(54, side == MeleeBattle.Top ? 15 : 115, 149, 55), box);
            for (int row = 0; row < MeleePickScreen.Rows; ++row)
                for (int column = 0; column <= MeleePickScreen.Columns; ++column)
                {
                    var r = MeleePickDrawing.CursorRect(side, row, column);
                    Assert.Equal((box.X + 3 + 18 * column, box.Y + 9 + 18 * row), (r.X, r.Y));
                }
        }
    }
}
