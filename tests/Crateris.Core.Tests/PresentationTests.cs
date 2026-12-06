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
/// and the synthetic show's every opcode edge; every call the same, at
/// the same tick, the flagship's picture and each rotation of it the same
/// pixels (their SHA-256s, as UQM's RotateFrame made them).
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
