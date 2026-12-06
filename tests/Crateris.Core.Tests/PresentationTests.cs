// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Crateris.Core.Content;
using Crateris.Core.World;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// The slide show player (endgame item 7) against UQM's own
/// (tests/golden/presentation.json): Victory with slides.ending run with
/// each flagship, with keys (three cancels, one in each sequence; cancels
/// the flushes forget; the skips, in waits and where they don't skip),
/// and the synthetic show's every opcode edge, and the synthetic
/// rotations (ANI frames at an angle, RotateFrame's cache); every call the
/// same, at the same tick, the flagship's picture and each rotation the
/// same pixels (their SHA-256s, as UQM's RotateFrame made them).
/// </summary>
[Trait("Topic", "drawing")]
public class PresentationTests
{
    private static readonly JsonElement Root = Golden.Load("presentation");
    private static readonly JsonElement Recorded = Root.GetProperty("scenarios");

    public static IEnumerable<object[]> Scenarios() =>
        Recorded.EnumerateArray().Select(s => new object[] { s.GetProperty("name").GetString()! });

    private static JsonElement Scenario(string name) =>
        Recorded.EnumerateArray().Single(s => s.GetProperty("name").GetString() == name);

    private static ModulesState Flagship(string name)
    {
        var f = Root.GetProperty("flagships").GetProperty(name);
        byte[] Slots(int i) => f[i].EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
        return new ModulesState(Slots(0), Slots(1), Slots(2), 0);
    }

    /// <summary>The package's slide shows, with the recording's synthetic ones as the recorder wrote them.</summary>
    private sealed class Content : ISlideContent
    {
        private readonly SlideContent _package;

        public Content(SlideContent package) => _package = package;

        public StringTable? Show(string path)
        {
            if (!Root.GetProperty("synthetic").TryGetProperty(path, out var cmds))
                return _package.Show(path);
            var text = new StringBuilder();
            int i = 0;
            foreach (var c in cmds.EnumerateArray())
                text.Append($"#(command {i++})\n{c.GetString()}\n");
            return StringTable.Parse(Encoding.UTF8.GetBytes(text.ToString()));
        }

        public int AniFrames(string path) => _package.AniFrames(path);
        public SpriteImage AniFrame(string path, int index) => _package.AniFrame(path, index);
        public SisPicture Flagship() => _package.Flagship();
    }

    private static SlideContent Package(ContentPackage p, string flagship) =>
        new(p, new AnimationSheets(p), Flagship(flagship));

    private static string ShowFile(ContentPackage p, string show) =>
        show == "ending" ? p.Resource(SlideContent.EndingResource).Value : show;

    private static SlidePresentation Run(ContentPackage p, JsonElement sc, Action<SlidePresentation>? keys = null)
    {
        var content = new Content(Package(p, sc.GetProperty("flagship").GetString()!));
        var player = new SlidePresentation(content, ShowFile(p, sc.GetProperty("show").GetString()!));
        foreach (var k in sc.GetProperty("keys").EnumerateArray())
            player.Press(Enum.Parse<SlideKey>(k[1].GetString()!, ignoreCase: true), k[0].GetInt64());
        keys?.Invoke(player);
        player.Finish();
        return player;
    }

    public static string Json(SlideCall c) => JsonSerializer.Serialize(new object[] { c.Time, c.Name }.Concat(c.Args));

    private static void Same(JsonElement sc, IReadOnlyList<SlideCall> got)
    {
        var want = sc.GetProperty("calls").EnumerateArray().Select(c => JsonNode.Parse(c.GetRawText())!.ToJsonString()).ToList();
        var g = got.Select(Json).ToList();
        for (int i = 0; i < Math.Max(want.Count, g.Count); ++i)
            Assert.True(i < want.Count && i < g.Count && want[i] == g[i],
                $"{sc.GetProperty("name").GetString()}, call {i}:\n UQM  {(i < want.Count ? want[i] : "(none)")}\n port {(i < g.Count ? g[i] : "(none)")}");
    }

    [ContentTheory]
    [MemberData(nameof(Scenarios))]
    public void Every_call_is_UQMs_at_its_tick(string name)
    {
        var sc = Scenario(name);
        TestContent.With(p => Same(sc, Run(p, sc).Calls));
    }

    [ContentFact]
    public void Three_escapes_end_each_sequence_and_the_ending_goes_on_after_each()
    {
        // Escape (cancel) once in each of the ending's three sequences: each ends only the one playing, CALL going
        // on to the next, and ending.txt itself runs out.
        var sc = Scenario("ending-three-cancels");
        var player = TestContent.With(p => Run(p, sc));
        var ends = player.Calls.Where(c => c.Name == "end").Select(c => $"{c.Args[0]}:{c.Args[1]}").ToList();
        Assert.Equal(new[]
        {
            "base/cutscene/ending/victory1.txt:cancel", "base/cutscene/ending/victory2.txt:cancel",
            "base/cutscene/ending/final.txt:cancel", "base/cutscene/ending/ending.txt:done",
        }, ends);
        Assert.Equal(3, player.Calls.Count(c => c.Name == "key"));
        Assert.Equal("over", player.Calls[^1].Name);
        Assert.True(player.Done);
        // Each cancel's show ends at the pass it reaches, and the next begins after the music's fade.
        var begins = player.Calls.Where(c => c.Name == "begin").Select(c => c.Time).ToList();
        var cancels = player.Calls.Where(c => c.Name == "end" && (string)c.Args[1] == "cancel").Select(c => c.Time).ToList();
        Assert.Equal(cancels[0] + SlidePresentation.OneSecond + 1, begins[2]);
        Assert.Equal(cancels[1] + SlidePresentation.OneSecond + 1, begins[3]);
    }

    [ContentFact]
    public void Every_angle_the_ending_draws_the_flagship_at_is_UQMs_rotation()
    {
        // The flagship's picture as Present_GenerateSIS makes it, and each of its rotations as RotateFrame makes it
        // (rotozoom.c without smoothing, the hot spot turned): the recording's pixels, for each kind of slot.
        var rotations = 0;
        foreach (var sc in Recorded.EnumerateArray().Where(s => s.GetProperty("show").GetString() == "ending"))
        {
            var ship = sc.GetProperty("flagship").GetString()!;
            var sis = TestContent.With(p => Package(p, ship).Flagship());
            var recorded = sc.GetProperty("calls").EnumerateArray().ToList();
            var done = recorded.First(c => c[1].GetString() == "sisdone");
            Assert.Equal(done[4].GetString(), SlideRotation.RgbSha(sis.Image));
            foreach (var r in recorded.Where(c => c[1].GetString() == "rotate"))
            {
                var img = SlideRotation.Rotate(sis.Image, r[2].GetInt32());
                Assert.Equal(new[] { r[3].GetInt32(), r[4].GetInt32(), r[5].GetInt32(), r[6].GetInt32() },
                    new[] { img.Width, img.Height, img.HotSpotX, img.HotSpotY });
                Assert.Equal(r[7].GetString(), SlideRotation.RgbSha(img));
                ++rotations;
            }
        }
        Assert.True(rotations >= 48 * 5, $"{rotations} rotations");
    }

    [ContentFact]
    public void An_ani_frame_rotates_and_the_rotation_is_kept_by_angle_and_kind_alone()
    {
        // The synthetic rotations (no shipped script rotates an ANI frame; the calls, rotations' pixels included, are
        // checked against UQM's with the other scenarios): intro.c keeps RotateFrame's picture while the angle and
        // the kind of DRAW (index or SIS) stay the same, whatever the frame.
        var player = TestContent.With(p => Run(p, Scenario("synthetic-rotations")));
        Assert.Equal("RsssRsRsRssRsRs", string.Concat(player.Calls.Where(c => c.Name is "rotate" or "stamp")
            .Select(c => c.Name == "rotate" ? 'R' : 's')));
        Assert.Equal(new[] { -30, -30, -30, 45, -90, -180 }, player.Calls.Where(c => c.Name == "rotate").Select(c => (int)c.Args[0]));
        var stamps = player.Calls.Where(c => c.Name == "stamp").Select(c => c.Picture!).ToList();
        // victory2's frame 1 at 30, again, then frame 2 at 30: frame 1's rotation each time.
        Assert.Same(stamps[0], stamps[1]);
        Assert.Same(stamps[0], stamps[2]);
        // DRAW SIS at that angle is rotated anew, and so is frame 2 by index after it at the same angle.
        Assert.NotSame(stamps[0], stamps[3]);
        Assert.NotSame(stamps[3], stamps[4]);
        Assert.NotSame(stamps[0], stamps[4]);
        // A new ANI file at the last angle: the old file's rotation drawn.
        Assert.Same(stamps[5], stamps[6]);
        // victory2's frames have no colour key: where the picture doesn't reach, its rotations are index 0, opaque
        // (transformSurfaceY's clearing; the target's key is uninitialised in UQM, undefined behaviour the port reads
        // as none), so is the background's turned round (one row it doesn't reach).
        Assert.Equal(255, stamps[0].Rgba[3]);
        Assert.Equal(255, stamps[4].Rgba[3]);
        Assert.Equal((320, 202), (stamps[8].Width, stamps[8].Height));
        Assert.All(Enumerable.Range(0, stamps[8].Width * stamps[8].Height), i => Assert.Equal(255, stamps[8].Rgba[i * 4 + 3]));
        // victory1's second frame has one (its .ani's index 0), and drawn unrotated it's transparent there; but
        // UQM 0.8.0 turns a palette picture's rotation target's key off (canvas.c's TFB_DrawCanvas_GetTransparentIndex
        // tests TFB_GetColorKey's result the wrong way round), so its rotation is opaque throughout: the corners
        // and its own key pixels its key's colour, index 0's (review round 2 of item 7: the port had kept them transparent).
        var frame = TestContent.With(p => Package(p, "gaps").AniFrame("base/cutscene/ending/victory1.ani", 1));
        Assert.Contains(Enumerable.Range(0, frame.Width * frame.Height), i => frame.Rgba[i * 4 + 3] == 0);
        var (kr, kg, kb, _) = frame.Blank!.Value;
        Assert.Equal((kr, kg, kb, (byte)255), stamps[7].Blank);
        Assert.Equal(new[] { kr, kg, kb, (byte)255 }, stamps[7].Rgba[..4]);
        Assert.All(Enumerable.Range(0, stamps[7].Width * stamps[7].Height), i => Assert.Equal(255, stamps[7].Rgba[i * 4 + 3]));
    }

    [Fact]
    public void A_rotation_starts_from_the_pictures_blank_and_copies_what_it_reaches()
    {
        // An 8 by 8 picture, opaque but for one transparent pixel in the middle with a colour of its own.
        var rgba = Enumerable.Repeat((byte)200, 8 * 8 * 4).ToArray();
        int mid = (4 * 8 + 4) * 4;
        (rgba[mid], rgba[mid + 1], rgba[mid + 2], rgba[mid + 3]) = ((byte)10, (byte)20, (byte)30, (byte)0);
        byte[] Corner(SpriteImage img) => img.Rgba[..4];
        bool Has(SpriteImage img, byte[] px) => Enumerable.Range(0, img.Width * img.Height).Any(i => img.Rgba.AsSpan(i * 4, 4).SequenceEqual(px));
        // A true colour picture with no colour key (an alpha channel's transparency): the target left zeroed, as
        // canvas.c leaves it, and the transparent pixel copied with its own colour (review round 1 of item 7: the
        // port had filled both with the first transparent pixel's colour).
        var plain = SlideRotation.Rotate(new SpriteImage(8, 8, 4, 4, rgba), 45);
        Assert.Equal(new byte[] { 0, 0, 0, 0 }, Corner(plain));
        Assert.True(Has(plain, new byte[] { 10, 20, 30, 0 }));
        Assert.Null(plain.Blank);
        // A keyed true colour one (the flagship's picture): the key's colour, transparent, and the transparent pixel
        // kept so.
        var keyed = SlideRotation.Rotate(new SpriteImage(8, 8, 4, 4, rgba) { Blank = (8, 8, 8, 0) }, 45);
        Assert.Equal(new byte[] { 8, 8, 8, 0 }, Corner(keyed));
        Assert.True(Has(keyed, new byte[] { 10, 20, 30, 0 }));
        // A palette one, keyed or not (its blank opaque): the key's index's colour (index 0's without one), opaque,
        // and the picture's own key pixel drawn opaque in its colour, the target having no key (review round 2 of
        // item 7: UQM 0.8.0's TFB_DrawCanvas_GetTransparentIndex's inverted test).
        var palette = SlideRotation.Rotate(new SpriteImage(8, 8, 4, 4, rgba) { Blank = (1, 2, 3, 255) }, 45);
        Assert.Equal(new byte[] { 1, 2, 3, 255 }, Corner(palette));
        Assert.True(Has(palette, new byte[] { 10, 20, 30, 255 }));
        Assert.All(Enumerable.Range(0, palette.Width * palette.Height), i => Assert.Equal(255, palette.Rgba[i * 4 + 3]));
    }

    // A PNG of 2 by 1 pixels: colour type 2 (RGB), 3 (palette: indices 0 and 1, colours (11, 12, 13) and
    // (21, 22, 23)) or 6 (RGBA).
    private static Png TinyPng(int colorType)
    {
        static uint Crc(byte[] data)
        {
            uint c = 0xffffffff;
            foreach (byte b in data)
            {
                c ^= b;
                for (int k = 0; k < 8; ++k)
                    c = (c & 1) != 0 ? 0xedb88320 ^ (c >> 1) : c >> 1;
            }
            return ~c;
        }
        var png = new List<byte> { 137, 80, 78, 71, 13, 10, 26, 10 };
        void Chunk(string type, byte[] body)
        {
            png.AddRange(BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(body.Length)));
            var typed = Encoding.ASCII.GetBytes(type).Concat(body).ToArray();
            png.AddRange(typed);
            png.AddRange(BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(Crc(typed))));
        }
        Chunk("IHDR", new byte[] { 0, 0, 0, 2, 0, 0, 0, 1, 8, (byte)colorType, 0, 0, 0 });
        byte[] row = colorType switch
        {
            2 => new byte[] { 0, 50, 60, 70, 80, 90, 100 },
            3 => new byte[] { 0, 1, 0 },
            _ => new byte[] { 0, 50, 60, 70, 0, 80, 90, 100, 255 },
        };
        if (colorType == 3)
            Chunk("PLTE", new byte[] { 11, 12, 13, 21, 22, 23 });
        using var z = new MemoryStream();
        using (var zs = new System.IO.Compression.ZLibStream(z, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
            zs.Write(row);
        Chunk("IDAT", z.ToArray());
        Chunk("IEND", Array.Empty<byte>());
        return Png.Decode(png.ToArray());
    }

    [Theory]
    [InlineData(3, 1, 21, 22, 23, 255)]   // a palette picture keyed (its .ani's index 1): that colour, opaque (UQM
                                          // 0.8.0 turns its rotation target's key off)
    [InlineData(3, -1, 11, 12, 13, 255)]  // one without a key: index 0's colour, opaque (UQM's key there is
                                          // uninitialised, undefined behaviour, read as none)
    [InlineData(2, 0, 0, 0, 0, 0)]        // true colour, its .ani's 0: black keyed, transparent
    [InlineData(2, -1, 0, 0, 0, 255)]     // true colour, no key, no alpha channel: the screen's format, opaque black
    [InlineData(6, -1, -1, 0, 0, 0)]      // an alpha channel, no key: left zeroed (null)
    public void A_frames_blank_is_what_UQMs_rotation_target_starts_as(int colorType, int transparent,
        int r, int g, int b, int a)
    {
        var sheet = SpriteSheet.Of(new[] { (new AnimationFrame("x.png", transparent, -1, 0, 0), TinyPng(colorType)) });
        var blank = sheet.Render(0, new ColorMaps()).Blank;
        if (r < 0)
            Assert.Null(blank);
        else
            Assert.Equal(((byte)r, (byte)g, (byte)b, (byte)a), blank);
    }

    [ContentFact]
    public void Advancing_with_the_clock_makes_the_same_calls_as_running_through()
    {
        // The client runs the player a frame at a time, its keys pressed as they come: the same calls.
        var sc = Scenario("ending-skips");
        TestContent.With(p =>
        {
            var content = new Content(Package(p, "every-module"));
            var player = new SlidePresentation(content, ShowFile(p, "ending"));
            var keys = sc.GetProperty("keys").EnumerateArray().Select(k => (At: k[0].GetInt64(), Key: k[1].GetString()!)).ToList();
            for (long now = 0; !player.Done; now += 14)
            {
                foreach (var k in keys.Where(k => k.At > now - 14 && k.At <= now))
                    player.Press(Enum.Parse<SlideKey>(k.Key, ignoreCase: true), k.At);
                player.Advance(now);
                Assert.True(player.Done || player.Now > now);
            }
            Same(sc, player.Calls);
        });
    }

    [ContentFact]
    public void The_screen_shows_the_slides_and_the_flagship_and_fades()
    {
        TestContent.With(p =>
        {
            var package = Package(p, "bomb-ship");
            var player = new SlidePresentation(package, package.EndingFile);
            var screen = new SlideScreen(package.AniFrame);
            // victory1's first picture, faded in by FTC 0: drawn, not black.
            long firstSis = 0;
            for (long now = 0; firstSis == 0; now += 14)
            {
                player.Advance(now);
                screen.Follow(player.Calls);
                if (player.Calls.Any(c => c.Name == "stamp" && (string)c.Args[0] == "rot"))
                    firstSis = now;
            }
            Assert.Equal(SlideScreen.Normal, screen.FadeAmount(player.Now));
            int lit = 0;
            for (int i = 0; i < screen.Shown.Length; i += 4)
                if (screen.Shown[i] + screen.Shown[i + 1] + screen.Shown[i + 2] > 0)
                    ++lit;
            Assert.True(lit > 20000, $"{lit} pixels lit");
            // The flagship's rotated picture is on it: its stamp's pixels as drawn somewhere in the clip.
            var rot = player.Calls.First(c => c.Name == "stamp" && (string)c.Args[0] == "rot");
            Assert.NotNull(rot.Picture);

            // victory1's FTB 400 at its end: black once its 336 ticks are over, half way through in between.
            player.Advance(9301);
            screen.Follow(player.Calls);
            var fade = player.Calls.Last(c => c.Name == "fade");
            Assert.Equal(new object[] { "black", 336 }, fade.Args);
            Assert.Equal(SlideScreen.Normal - SlideScreen.Normal * 168 / 336, screen.FadeAmount(fade.Time + 168));
            Assert.Equal(SlideScreen.Black, screen.FadeAmount(fade.Time + 336));
            Assert.All(screen.Faded(fade.Time + 400).Where((_, i) => i % 4 != 3), b => Assert.Equal(0, b));
        });
    }

    [Fact]
    public void A_new_fade_starts_where_the_last_one_ends()
    {
        // cmap.c's finishPendingFade: FTW 300 then, before it ends, FTC 100 fades from white, not from part way.
        var screen = new SlideScreen((_, _) => throw new InvalidOperationException());
        screen.Paint(new SlideCall(100, "fade", new object[] { "white", 252 }));
        Assert.Equal(255 + 255 * 50 / 252, screen.FadeAmount(150));
        screen.Paint(new SlideCall(150, "fade", new object[] { "color", 84 }));
        Assert.Equal(SlideScreen.White, screen.FadeAmount(150));
        Assert.Equal(SlideScreen.White - 255 * 42 / 84, screen.FadeAmount(192));
        Assert.Equal(SlideScreen.Normal, screen.FadeAmount(1000));
        screen.Paint(new SlideCall(1000, "fade", new object[] { "black", 0 }));
        Assert.Equal(SlideScreen.Black, screen.FadeAmount(1000));
    }

    [Theory]
    [InlineData("1 2 3", 3, new[] { 1, 2, 3 })]
    [InlineData("  -7 +8", 2, new[] { -7, 8 })]
    [InlineData("", -1, new int[0])]
    [InlineData("   ", -1, new int[0])]
    [InlineData("x 1", 0, new int[0])]
    [InlineData("12abc 5", 1, new[] { 12 })]
    [InlineData("4 5", 2, new[] { 4, 5 })]
    public void Numbers_are_read_as_sscanf_reads_them(string s, int count, int[] values)
    {
        var into = new int[5];
        Assert.Equal(count, SlideScan.Ints(s, 5, into));
        Assert.Equal(values, into.Take(Math.Max(0, count)).ToArray());
    }

    [Fact]
    public void Bilinear_scaling_puts_the_hot_spot_on_a_whole_pixel_and_pads_the_edges()
    {
        // GetScaledExtent for TFB_SCALE_BILINEAR: a 10 by 6 picture, hot spot (3, 3), at 128: hot spot 1.5 moved
        // to 2 (the size growing with it), the size padded to whole pixels.
        var rgba = Enumerable.Repeat((byte)255, 10 * 6 * 4).ToArray();
        var img = ScreenRaster.RescaleBilinear(new SpriteImage(10, 6, 3, 3, rgba), 128);
        Assert.Equal((6, 4, 2, 2), (img.Width, img.Height, img.HotSpotX, img.HotSpotY));
        // Inside an opaque white picture everything is opaque white.
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, img.Rgba.AsSpan(((1 * 6) + 1) * 4, 4).ToArray());
    }
}
