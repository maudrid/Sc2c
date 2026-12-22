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
/// The slide show player (endgame items 7, 8 and 9) against UQM's own
/// (tests/golden/presentation.json): Introduction with slides.intro (no
/// key, one Esc, an Esc in its words' fade, one the first flush forgets,
/// the skips); Victory with slides.ending run with
/// each flagship, with keys (three cancels, one in each sequence; cancels
/// the flushes forget; the skips, in waits and where they don't skip; a
/// cancel during final.txt's first words' fade), and the synthetic show's
/// every opcode edge, the synthetic rotations (ANI frames at an angle,
/// RotateFrame's cache) and the synthetic text show's (with and without a
/// select and a cancel during its transitions); every call the same, at
/// the same tick (each text's string, place, colour and font, each
/// transition's rectangle and steps), the flagship's picture and each
/// rotation the same pixels (their SHA-256s, as UQM's RotateFrame made
/// them); the words drawn on the screen and their transitions' blend.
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
        public UqmFont? Font(string path) => _package.Font(path);
    }

    private static SlideContent Package(ContentPackage p, string? flagship) =>
        new(p, new AnimationSheets(p), flagship is null ? null : Flagship(flagship));

    private static string ShowFile(ContentPackage p, string show) =>
        show == "ending" ? p.Resource(SlideContent.EndingResource).Value
        : show == "intro" ? p.Resource(SlideContent.IntroResource).Value : show;

    /// <summary>The player for a show: "intro" run by Introduction (endgame item 9), any other by Victory.</summary>
    private static SlidePresentation Player(ContentPackage p, ISlideContent content, string show) =>
        show == "intro" ? SlidePresentation.Introduction(content, ShowFile(p, show)) : new SlidePresentation(content, ShowFile(p, show));

    private static SlidePresentation Run(ContentPackage p, JsonElement sc, Action<SlidePresentation>? keys = null)
    {
        var content = new Content(Package(p, sc.GetProperty("flagship").GetString()!));
        var player = Player(p, content, sc.GetProperty("show").GetString()!);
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
    public void One_escape_ends_the_intro_and_its_fade_follows()
    {
        // The intro (endgame item 9) CALLs nothing: one Escape ends it, then Introduction's half-second fade to black
        // after the music's second, and it's over. With no key it runs out; nothing comes before its show.
        var cancelled = TestContent.With(p => Run(p, Scenario("intro-cancel")));
        var full = TestContent.With(p => Run(p, Scenario("intro")));
        Assert.Equal(new[] { "base/cutscene/intro/intro.txt:cancel" },
            cancelled.Calls.Where(c => c.Name == "end").Select(c => $"{c.Args[0]}:{c.Args[1]}"));
        Assert.Equal(new[] { "base/cutscene/intro/intro.txt:done" },
            full.Calls.Where(c => c.Name == "end").Select(c => $"{c.Args[0]}:{c.Args[1]}"));
        foreach (var player in new[] { cancelled, full })
        {
            Assert.True(player.Done);
            Assert.Equal("load", player.Calls[0].Name);
            Assert.Equal(0, player.Calls.Single(c => c.Name == "begin").Time);
            long end = player.Calls.Single(c => c.Name == "end").Time;
            var last = player.Calls.Last(c => c.Name == "fade");
            Assert.Equal(new object[] { "black", SlidePresentation.OneSecond / 2 }, last.Args);
            Assert.Equal(end + SlidePresentation.OneSecond + 1, last.Time);
            Assert.Equal(("over", last.Time + SlidePresentation.OneSecond / 2 + 1), (player.Calls[^1].Name, player.Calls[^1].Time));
        }
        Assert.True(cancelled.Now < full.Now / 4);
        // Its words, in slides.fon and starcon.fon as it loads them.
        Assert.StartsWith("Fight for Earth and the Alliance", full.Words.Last().Text);
        Assert.Contains(full.Words, w => w.Text.StartsWith("And if the war with the Ur-Quan"));
        Assert.Contains(full.Words, w => w.Text.StartsWith("Based on the source code"));
    }

    [ContentFact]
    public void The_intro_runs_with_no_flagship_and_a_frame_at_a_time()
    {
        // The intro draws no flagship (SlideContent without one: every slot empty), and the client's frame by frame
        // advance with the skips pressed as they come makes UQM's calls.
        var sc = Scenario("intro-skips");
        TestContent.With(p =>
        {
            var player = SlidePresentation.Introduction(Package(p, null), ShowFile(p, "intro"));
            var keys = sc.GetProperty("keys").EnumerateArray().Select(k => (At: k[0].GetInt64(), Key: k[1].GetString()!)).ToList();
            for (long now = 0; !player.Done; now += 14)
            {
                foreach (var k in keys.Where(k => k.At > now - 14 && k.At <= now))
                    player.Press(Enum.Parse<SlideKey>(k.Key, ignoreCase: true), k.At);
                player.Advance(now);
            }
            Same(sc, player.Calls);
            Assert.DoesNotContain(player.Calls, c => c.Name is "sis" or "sisdone");
            // Should a script draw it: the flagship with every slot empty, as the recording's empty one.
            var empty = Scenario("ending-empty").GetProperty("calls").EnumerateArray().First(c => c[1].GetString() == "sisdone");
            Assert.Equal(empty[4].GetString(), SlideRotation.RgbSha(Package(p, null).Flagship().Image));
        });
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
    private static Png TinyPng(int colorType) => Png.Decode(TinyPngBytes(colorType));

    internal static byte[] TinyPngBytes(int colorType) => PngBytes(2, 1, colorType, colorType switch
    {
        2 => new byte[] { 0, 50, 60, 70, 80, 90, 100 },
        3 => new byte[] { 0, 1, 0 },
        _ => new byte[] { 0, 50, 60, 70, 0, 80, 90, 100, 255 },
    });

    /// <summary>A PNG up to 255 by 255 of its rows, each after its filter's byte.</summary>
    internal static byte[] PngBytes(byte width, byte height, int colorType, byte[] rows)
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
        Chunk("IHDR", new byte[] { 0, 0, 0, width, 0, 0, 0, height, 8, (byte)colorType, 0, 0, 0 });
        if (colorType == 3)
            Chunk("PLTE", new byte[] { 11, 12, 13, 21, 22, 23 });
        using var z = new MemoryStream();
        using (var zs = new System.IO.Compression.ZLibStream(z, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
            zs.Write(rows);
        Chunk("IDAT", z.ToArray());
        Chunk("IEND", Array.Empty<byte>());
        return png.ToArray();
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

    // ------------------------------------------------------------ the text (endgame item 8)

    private static readonly string[] FinalWords =
    {
        "When I awoke, there was an angel / floating above me.", "I knew I was dead.",
        "But if one HAS to die, I thought / to myself...",
    };

    [ContentFact]
    public void Finals_words_are_put_up_each_faded_in_and_out()
    {
        var sc = Scenario("ending-new-game");
        var player = TestContent.With(p => Run(p, sc));
        // final.txt's 42 TFIs, its words as the content has them, slides.fon loaded once.
        Assert.Equal(42, player.Words.Count);
        Assert.Equal(FinalWords, player.Words.Take(3).Select(w => w.Text));
        var fonts = player.Calls.Where(c => c.Name == "font").ToList();
        Assert.Equal(new object[] { "base/fonts/slides.fon", 20 }, Assert.Single(fonts).Args);
        // Each fades in and out: 84 transitions of 440 ticks, ending at 255.
        var transitions = player.Calls.Where(c => c.Name == "transition").ToList();
        Assert.Equal(84, transitions.Count);
        foreach (var t in transitions)
        {
            var steps = player.Calls.SkipWhile(c => c != t).Skip(1).TakeWhile(c => c.Name == "transitionstep").ToList();
            Assert.Equal(55, steps.Count);
            Assert.Equal(255, (int)steps[^1].Args[0]);
            Assert.Equal(t.Time + 440, steps[^1].Time);
        }
        // The text is drawn in slides.fon, traced: the four traces in TBC's black and the words in TC's white.
        var first = player.Calls.Where(c => c.Name == "text" && (string)c.Args[0] == "When I awoke, there was an angel").ToList();
        Assert.All(first, c => Assert.NotNull(c.Font));
        Assert.Equal(new[] { "12,28,120", "12,28,120", "12,28,120", "12,28,120", "12,28,120", "0,0,0", "0,0,0", "0,0,0", "0,0,0",
            "255,255,255" }, first.Take(10).Select(c => $"{c.Args[4]},{c.Args[5]},{c.Args[6]}"));
    }

    // The ending run to final.txt's first words, its calls painted one by one: the screen after each call.
    private static IEnumerable<(SlideCall Call, SlideScreen Screen)> PaintedToTheFirstWords(ContentPackage p)
    {
        var package = Package(p, "new-game");
        var player = new SlidePresentation(package, package.EndingFile);
        player.Finish();
        var screen = new SlideScreen(package.AniFrame);
        var fin = player.Calls.First(c => c.Name == "begin" && (string)c.Args[0] == "base/cutscene/ending/final.txt");
        foreach (var c in player.Calls)
        {
            screen.Paint(c);
            yield return (c, screen);
            if (c.Time > fin.Time && c.Name == "unbatch" && player.Calls[player.Calls.IndexOf(c) - 1].Name == "transitionstep")
                yield break;
        }
    }

    [ContentFact]
    public void Finals_first_words_are_on_the_screen_white_and_traced_in_black()
    {
        TestContent.With(p =>
        {
            byte[] shown = PaintedToTheFirstWords(p).Last().Screen.Shown.ToArray();
            var font = UqmFont.LoadFolder(p, "base/fonts/slides.fon")!;
            // TVA T: the first line's baseline is the font's Leading (20) into the clip (at 20), the second's 20 below.
            var lines = new[] { font.Layout("When I awoke, there was an angel", 160, 40, TextAlign.Center),
                font.Layout("floating above me.", 160, 60, TextAlign.Center) };
            var covered = new HashSet<(int, int)>();
            var solid = new List<(int, int)>();
            foreach (var l in lines)
                foreach (var g in l.Glyphs)
                    for (int y = 0; y < g.Glyph.Height; ++y)
                        for (int x = 0; x < g.Glyph.Width; ++x)
                        {
                            byte a = g.Glyph.Alpha[y * g.Glyph.Width + x];
                            if (a > 0)
                                covered.Add((g.Left + x, g.Top + y));
                            if (a == 255)
                                solid.Add((g.Left + x, g.Top + y));
                        }
            byte[] Px((int X, int Y) q) => shown.AsSpan((q.Y * 320 + q.X) * 4, 3).ToArray();
            Assert.True(solid.Count > 200, $"{solid.Count} solid pixels");
            // Every solid pixel of the words is white; every pixel beside one that no character touches is the trace's black.
            Assert.All(solid, q => Assert.Equal(new byte[] { 255, 255, 255 }, Px(q)));
            var traced = solid.SelectMany(q => new[] { (q.Item1 - 1, q.Item2), (q.Item1 + 1, q.Item2), (q.Item1, q.Item2 - 1),
                (q.Item1, q.Item2 + 1) }).Where(q => !covered.Contains(q)).Distinct().ToList();
            Assert.True(traced.Count > 100, $"{traced.Count} traced pixels");
            Assert.All(traced, q => Assert.Equal(new byte[] { 0, 0, 0 }, Px(q)));
        });
    }

    [ContentFact]
    public void A_transition_blends_from_its_source_to_the_new_words_within_its_rectangle()
    {
        TestContent.With(p =>
        {
            var steps = PaintedToTheFirstWords(p).Select(s => (s.Call, Displayed: s.Screen.Displayed.ToArray(),
                Shown: s.Screen.Shown.ToArray(), s.Screen.TransitionAmount)).ToList();
            int start = steps.FindLastIndex(s => s.Call.Name == "transition");
            var source = steps.Last(s => s.Call.Name == "transitionsource");
            var transition = steps[start];
            // The source is the slide with the words in the fade colour; the rectangle is TFI's, the first two lines'.
            Assert.Equal(new object[] { 0, 20, 320, 60 }, transition.Call.Args);
            Assert.Equal(new object[] { 0, 18, 320, 64 }, source.Call.Args);
            // As it starts (amount 0) the screen shows the source within the rectangle, the new words already drawn
            // under it (the batch let go); at 255 the new words alone.
            Assert.Equal(0, transition.TransitionAmount);
            Assert.NotEqual(transition.Shown, source.Shown);
            Assert.Equal(source.Shown, transition.Displayed);
            var end = steps[^2];
            Assert.Equal(255, end.TransitionAmount);
            Assert.Equal(end.Shown, end.Displayed);
            // In between, each pixel is the source's over the new at 255 minus the amount; outside the rectangle the new.
            var mid = steps.Skip(start).First(s => s.Call.Name == "transitionstep" && s.TransitionAmount >= 127);
            int a = 255 - mid.TransitionAmount, changed = 0;
            for (int i = 0; i < mid.Shown.Length; i += 4)
            {
                int y = i / 4 / 320;
                for (int k = 0; k < 3; ++k)
                {
                    int want = y >= 20 && y < 80 ? (source.Shown[i + k] * a + mid.Shown[i + k] * (255 - a) + 127) / 255 : mid.Shown[i + k];
                    Assert.Equal(want, mid.Displayed[i + k]);
                }
                if (source.Shown[i] != mid.Shown[i])
                    ++changed;
            }
            Assert.True(changed > 300, $"{changed} pixels changed");
        });
    }

    [ContentFact]
    public void Escape_during_a_text_fade_ends_the_show_after_it()
    {
        // A cancel during final.txt's first TFI's transition (which reads no keys) reaches the pass after it: final.txt
        // ends there, the ending goes on.
        var player = TestContent.With(p => Run(p, Scenario("ending-cancel-in-text")));
        var fin = player.Calls.First(c => c.Name == "begin" && (string)c.Args[0] == "base/cutscene/ending/final.txt").Time;
        var transition = player.Calls.First(c => c.Name == "transition" && c.Time > fin);
        var end = player.Calls.Single(c => c.Name == "end" && (string)c.Args[0] == "base/cutscene/ending/final.txt");
        Assert.Equal(new object[] { "base/cutscene/ending/final.txt", "cancel" }, end.Args);
        Assert.Equal(transition.Time + 440, end.Time);
        Assert.Single(player.Words);
        Assert.True(player.Done);
        // In the synthetic text show: a select during a TFI's transition skips the WAIT after it, a cancel during a
        // TFO's ends the show at the WAIT after that.
        var keyed = TestContent.With(p => Run(p, Scenario("synthetic-text-keys")));
        var plain = TestContent.With(p => Run(p, Scenario("synthetic-text")));
        long SecondTfo(SlidePresentation pl) => pl.Calls.Where(c => c.Name == "transition").Skip(2).First().Time;
        Assert.Equal(420, SecondTfo(plain) - SecondTfo(keyed));   // WAIT 500's 420 ticks
        Assert.Equal(new object[] { "synthetic/text.txt", "cancel" }, keyed.Calls.Single(c => c.Name == "end").Args);
        Assert.DoesNotContain(keyed.Calls, c => c.Name == "load" && (string)c.Args[0] == "synthetic/textinner.txt");
    }

    [ContentFact]
    public void A_tfo_draws_what_its_lines_read_in_the_buffer_now()
    {
        // intro.c keeps TFI's lines as places in the show's buffer, which TEXT, ANI and FONT write over before TFO.
        var player = TestContent.With(p => Run(p, Scenario("synthetic-text")));
        var drawn = player.Calls.Where(c => c.Name == "text").Select(c => (string)c.Args[0]).ToHashSet();
        Assert.Contains("\u00a9\u00c3\u00a9", drawn);   // the middle of TEXT's é é é é
        Assert.Contains("base/cutscene/ending/ending.ani", drawn);
        Assert.Contains("cutscene/ending/ending.ani", drawn);
        Assert.Contains("line 10 xxxxxxxxxxxxx", drawn);   // the buffer's 511 bytes
        Assert.DoesNotContain(drawn, w => w.StartsWith("line 11"));
        // The called show starts with no font and gives the caller's back as it ends.
        int end = player.Calls.FindIndex(c => c.Name == "end" && (string)c.Args[0] == "synthetic/textinner.txt");
        Assert.Equal(new[] { "setfont:", "setfont:base/fonts/slides.fon", "clip:0" },
            player.Calls.Skip(end + 1).Take(3).Select(c => $"{c.Name}:{c.Args[0]}"));
    }

    [Theory]
    [InlineData("FFFFFF", true, 0xffffffu)]
    [InlineData("  0C1C78", true, 0x0c1c78u)]
    [InlineData("0x000080", true, 0x80u)]
    [InlineData("+0x10", true, 0x10u)]
    [InlineData("-1", true, 0xffffffffu)]
    [InlineData("-10", true, 0xfffffff0u)]
    [InlineData("1FFFFFFFFF", true, 0xffffffffu)]          // past 32 bits: kept to 32
    [InlineData("123456789abcdef0123", true, 0xffffffffu)]  // past 64 bits: strtoul's ULONG_MAX
    [InlineData("-123456789abcdef0123", true, 0xffffffffu)]
    [InlineData("0x", true, 0u)]
    [InlineData("12zz", true, 0x12u)]
    [InlineData("zz", false, 0u)]
    [InlineData("-", false, 0u)]
    [InlineData("", false, 0u)]
    public void Colours_are_read_as_glibcs_sscanf_reads_hex(string s, bool read, uint value)
    {
        Assert.Equal(read, SlideScan.Hex(s, out uint got));
        if (read)
            Assert.Equal(value, got);
    }

    [ContentFact]
    public void A_text_is_drawn_only_within_its_clip()
    {
        TestContent.With(p =>
        {
            var font = UqmFont.LoadFolder(p, "base/fonts/slides.fon")!;
            const string words = "When I awoke, there was an angel";
            SlideScreen Painted(int cx, int cy, int cw, int ch)
            {
                var screen = new SlideScreen((_, _) => throw new InvalidOperationException());
                screen.Paint(new SlideCall(0, "text", new object[] { words, 160, 30, 1, 255, 255, 255, "base/fonts/slides.fon",
                    cx, cy, cw, ch }) { Font = font, Text = System.Text.Encoding.ASCII.GetBytes(words) });
                return screen;
            }
            byte[] whole = Painted(0, 0, 320, 240).Shown.ToArray();
            byte[] blank = new SlideScreen((_, _) => throw new InvalidOperationException()).Shown.ToArray();
            // Inside the clip the words as drawn unclipped; outside it nothing: a clip cutting the words on the left,
            // the right and the top (their tops reach above 20), and one cutting them along the bottom (the
            // baseline is at 30).
            foreach (var (cx, cy, cw, ch) in new[] { (100, 20, 120, 200), (0, 0, 320, 25) })
            {
                byte[] clipped = Painted(cx, cy, cw, ch).Shown.ToArray();
                int inside = 0, outside = 0;
                for (int y = 0; y < 240; ++y)
                    for (int x = 0; x < 320; ++x)
                    {
                        int i = (y * 320 + x) * 4;
                        bool drawn = !whole.AsSpan(i, 4).SequenceEqual(blank.AsSpan(i, 4));
                        if (x >= cx && x < cx + cw && y >= cy && y < cy + ch)
                        {
                            Assert.True(whole.AsSpan(i, 4).SequenceEqual(clipped.AsSpan(i, 4)), $"inside at {x},{y}");
                            inside += drawn ? 1 : 0;
                        }
                        else
                        {
                            Assert.True(blank.AsSpan(i, 4).SequenceEqual(clipped.AsSpan(i, 4)), $"outside at {x},{y}");
                            outside += drawn ? 1 : 0;
                        }
                    }
                Assert.True(inside > 100, $"{inside} pixels drawn inside ({cx}, {cy}, {cw}, {ch})");
                Assert.True(outside > 100, $"{outside} pixels clipped ({cx}, {cy}, {cw}, {ch})");
            }
            // The first clip cuts the words' tops too: the unclipped words reach above row 20 between its sides.
            Assert.Contains(Enumerable.Range(0, 20 * 320).Where(i => i % 320 >= 100 && i % 320 < 220),
                i => !whole.AsSpan(i * 4, 4).SequenceEqual(blank.AsSpan(i * 4, 4)));
        });
    }

    [Fact]
    public void A_text_without_a_font_draws_nothing()
    {
        var screen = new SlideScreen((_, _) => throw new InvalidOperationException());
        var before = screen.Shown.ToArray();
        screen.Paint(new SlideCall(0, "text", new object[] { "words", 160, 100, 1, 255, 255, 255, "", 0, 20, 320, 200 })
            { Text = "words"u8.ToArray() });
        Assert.Equal(before, screen.Shown);
    }
}
