// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using System.Text.Json;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Session;
using Crateris.Core.World;
using Crateris.Presentation;
using Xunit;

namespace Crateris.Core.Tests;

/// <summary>
/// The star map's model (docs/plans/stage-6.md, 6b item 3) against UQM's
/// own map driven by the same keys (tests/golden/starmap.json, recorded by
/// golden/starmap.c running pstarmap.c's StarMap with gameinp.c's repeat
/// and getchar.c's text entry): each scenario's steps go to the port's
/// model as keys, characters and frames at the same times, and after each
/// one the model's cursor, origin, zoom, autopilot, the title box's,
/// message box's and status line's words, the search's text, the sounds
/// and the time it waits until are UQM's, as is whether the frame did
/// anything at all. The words are the content's, so they're compared by
/// their hashes.
/// </summary>
[Trait("Topic", "hyperspace")]
public class StarMapScreenTests
{
    private static readonly JsonElement Recorded = Golden.Load("starmap").GetProperty("scenarios");
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

    private sealed record Content(Names Names, UqmFont Tiny, JoystickAlphabet? Joy);

    private static readonly Lazy<Content> Loaded = new(() => TestContent.With(p =>
    {
        var joy = StringTable.Load(p, "text.joyalpha");
        return new Content(Names.Load(p), UqmFont.Load(p, "font.tiny"),
            JoystickAlphabet.Of(Enumerable.Range(0, joy.Count).Select(i => joy[i]).ToList()));
    }));

    private static readonly Lazy<StarMap> Stars = new(() => StarMap.Load(DataDir));

    public static IEnumerable<object[]> Scenarios() =>
        Recorded.EnumerateArray().Select(s => new object[] { s.GetProperty("name").GetString()! });

    private static StarMapScreen NewScreen()
    {
        var c = Loaded.Value;
        return new StarMapScreen(Stars.Value, c.Names, c.Joy, StarMapText.MessageFits(c.Tiny));
    }

    private static (short X, short Y) Point(JsonElement e)
    {
        var p = e.Ints();
        return ((short)p[0], (short)p[1]);
    }

    private static string? Hash(string? text) => text is null ? null : Golden.Sha256(Encoding.UTF8.GetBytes(text));

    private static void Apply(StarMapScreen map, JsonElement events)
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

    [ContentTheory]
    [MemberData(nameof(Scenarios))]
    public void TheMapDoesWhatUqmsDoes(string name)
    {
        var sc = Recorded.EnumerateArray().Single(s => s.GetProperty("name").GetString() == name);
        var map = NewScreen();
        var ship = Point(sc.GetProperty("ship"));
        (short X, short Y)? autopilot = sc.GetProperty("autopilot").ValueKind == JsonValueKind.Null
            ? null : Point(sc.GetProperty("autopilot"));
        bool quasi = sc.GetProperty("quasi").GetBoolean(), portal = sc.GetProperty("portal").GetBoolean();
        var steps = sc.GetProperty("steps").EnumerateArray().ToList();
        var after = sc.GetProperty("after").EnumerateArray().ToList();
        Assert.Equal(steps.Count, after.Count);
        for (int i = 0; i < steps.Count; ++i)
        {
            var step = steps[i];
            var r = after[i];
            long t = step.GetProperty("t").GetInt64();
            Apply(map, step.GetProperty("events"));
            var done = StarMapStep.None;
            var sounds = new List<MenuSound>();
            switch (step.GetProperty("kind").GetString())
            {
                case "open":
                    map.Open(t, ship, autopilot, quasi, portal);
                    sounds.AddRange(map.Sounds);
                    break;
                case "turn":
                    done = map.Step(t);
                    sounds.AddRange(map.Sounds);
                    break;
                case "abort":
                    done = map.Close(t);
                    sounds.AddRange(map.Sounds);
                    break;
            }
            if (!map.IsOpen)
                autopilot = map.Autopilot;   // GLOBAL (autopilot), kept to the next opening
            string at = $"{name} step {i} ({step.GetProperty("kind").GetString()} {t} {step.GetProperty("events")})";
            Assert.True(r.GetProperty("skipped").GetBoolean() == ((done & StarMapStep.Asleep) != 0), $"{at}: skipped");
            Assert.True(r.GetProperty("open").GetBoolean() == map.IsOpen, $"{at}: open");
            Assert.True(r.GetProperty("search").GetBoolean() == map.Searching, $"{at}: search");
            Assert.True(Point(r.GetProperty("cursor")) == map.Cursor, $"{at}: cursor {map.Cursor}, UQM's {r.GetProperty("cursor")}");
            Assert.True(Point(r.GetProperty("origin")) == map.Origin, $"{at}: origin {map.Origin}, UQM's {r.GetProperty("origin")}");
            Assert.True(r.GetProperty("zoom").GetInt32() == map.Zoom, $"{at}: zoom {map.Zoom}");
            var ap = r.GetProperty("autopilot");
            Assert.True((ap.ValueKind == JsonValueKind.Null ? ((short, short)?)null : Point(ap)) == map.Autopilot,
                $"{at}: autopilot {map.Autopilot}, UQM's {ap}");
            Assert.True(r.GetProperty("title").GetString() == map.Title, $"{at}: title '{map.Title}', UQM's {r.GetProperty("title")}");
            var msg = r.GetProperty("msg");
            string? want = msg.ValueKind == JsonValueKind.Null ? null
                : $"{msg[0].GetString()} {msg[1].GetInt32()} {msg[2].GetInt32()} {msg[3].GetInt32()}";
            string? got = map.Message is { } m ? $"{Hash(m.Text)} {m.CursorPos} {m.ExPos} {(int)m.Flags}" : null;
            Assert.True(want == got, $"{at}: message {got} ('{map.Message?.Text}'), UQM's {want}");
            // The message box's flash (stage 6b item 6's review rounds 1 and 2): set by a DSME_SETFR message drawn,
            // stopped by a DSME_CLEARFR one even when it's refused for its width, so off after the search's end
            // (its DSME_CLEARFR, pstarmap.c:1203, under the plain readout drawn after it in the same turn).
            Assert.True(r.GetProperty("msgflash").GetBoolean() == map.MessageFlashing,
                $"{at}: the message {(map.MessageFlashing ? "flashes" : "doesn't flash")}, UQM's {r.GetProperty("msgflash")}");
            if (!map.Searching)
                Assert.False(map.MessageFlashing, $"{at}: the message flashes outside the search");
            Assert.True(r.GetProperty("status").GetString() == Hash(map.Status), $"{at}: status '{map.Status}'");
            var entry = r.GetProperty("entry");
            want = entry.ValueKind == JsonValueKind.Null ? null
                : $"{entry[0].GetString()} {entry[1].GetInt32()} {entry[2].GetBoolean()}";
            got = map.SearchEntry is { } e ? $"{Hash(e.Text)} {e.Cursor} {e.JoystickMode}" : null;
            Assert.True(want == got, $"{at}: search text {got} ('{map.SearchEntry?.Text}'), UQM's {want}");
            var wantSounds = r.GetProperty("sounds").EnumerateArray().Select(s => s.GetString()).ToList();
            var gotSounds = sounds.Select(s => s.ToString().ToLowerInvariant()).ToList();
            Assert.True(wantSounds.SequenceEqual(gotSounds),
                $"{at}: sounds [{string.Join(", ", gotSounds)}], UQM's [{string.Join(", ", wantSounds)}]");
            Assert.True(r.GetProperty("clock").GetInt64() == map.WakeAt, $"{at}: clock {map.WakeAt}, UQM's {r.GetProperty("clock")}");
        }
        Assert.False(map.IsOpen);
    }

    [ContentFact]
    public void ClosedBeforeItsFirstFrameItClosesAsUqmsDoes()
    {
        // CHECK_ABORT set before the map's first frame: UQM's DoMoveCursor
        // takes a turn to start (the readout drawn), then the next closes it
        // as Escape does (the reviewer's recording of "open abort .": the
        // title the ship's place, an autopilot at it cleared). The port's
        // Close takes both turns at once.
        var map = NewScreen();
        map.Open(0, (5000, 5000), (5000, 5000), false, false);
        Assert.Null(map.Title);
        var step = map.Close(0);
        Assert.True((step & StarMapStep.Closed) != 0, $"{step}");
        Assert.False(map.IsOpen);
        Assert.Equal("500.0 : 500.0", map.Title);
        Assert.Equal(StarMapScreen.Coordinates(map.ShipPlace), map.Title);
        Assert.Null(map.Autopilot);
        Assert.Null(map.Message);
        Assert.Null(map.Status);
        // An autopilot elsewhere is kept.
        map = NewScreen();
        map.Open(0, (5000, 5000), (100, 100), false, false);
        Assert.True((map.Close(0) & StarMapStep.Closed) != 0);
        Assert.False(map.IsOpen);
        Assert.Equal(((short)100, (short)100), map.Autopilot);
    }

    [Fact]
    public void TheKeysAreBoundAsMenuKeysBindsThem()
    {
        // menu.key's names in controls.h's order from KEY_MENU_UP, as MenuKeys' bits.
        string[] names =
        {
            "up", "down", "left", "right", "select", "cancel", "special", "pageup", "pagedown", "home", "end",
            "zoomin", "zoomout", "delete", "backspace", "editcancel", "search", "next",
        };
        var bindings = Golden.Load("starmap").GetProperty("bindings");
        foreach (var key in bindings.EnumerateObject())
        {
            var want = key.Value.EnumerateArray().Aggregate(MenuKeys.None,
                (k, n) => k | (MenuKeys)(1 << Array.IndexOf(names, n.GetString())));
            Assert.True(want == MenuKeyBindings.Of(key.Name), $"{key.Name}: {MenuKeyBindings.Of(key.Name)}, menu.key's {want}");
        }
        Assert.Equal(bindings.EnumerateObject().Count(), MenuKeyBindings.Count);
        Assert.Equal(MenuKeys.None, MenuKeyBindings.Of("a"));
    }

    [ContentFact]
    public void TheClustersNamesAreAllDifferentSoTheSearchsOrderIsSettled()
    {
        // qsort isn't stable: UQM's order is settled only if no two stars compare equal.
        var names = Loaded.Value.Names;
        var pairs = Stars.Value.Stars.Select(s => (names.GameString(s.NamePostfix), s.NamePrefix)).ToList();
        Assert.Equal(pairs.Count, pairs.Distinct().Count());
        var clusters = Stars.Value.Stars.Select(s => s.NamePostfix).Distinct().Select(names.GameString).ToList();
        Assert.Equal(clusters.Count, clusters.Distinct().Count());
    }

    /// <summary>
    /// The Arilou's portal opening or closing while the map is open (rule 9)
    /// with the cursor on its pixel: the readout (the cursor's snap, the
    /// title box, the message box) stays as it was until the cursor's next
    /// move, as UQM's UpdateCursorInfo runs only then (reading (hp)); the
    /// cursor moved off and back snaps to the portal and names it while it's
    /// open, and doesn't once it has closed.
    /// </summary>
    [ContentFact]
    public void ThePortalOpeningOrClosingShowsInTheReadoutAtTheCursorsNextMove()
    {
        var map = NewScreen();
        (short X, short Y) portal = (StarMap.ArilouPortalX, StarMap.ArilouPortalY);
        string name = Loaded.Value.Names.GameString(StarMapScreen.PortalNameString);
        long t = 0;
        void Turn(MenuKeys key = MenuKeys.None)
        {
            if (key != MenuKeys.None)
                map.Input.KeyDown(key);
            t += 14;
            Assert.Equal(StarMapStep.None, map.Step(t));
            if (key != MenuKeys.None)
                map.Input.KeyUp(key);
        }
        void Readout(bool named)
        {
            Assert.Equal(named, map.Cursor == portal);
            Assert.Equal(named, map.Message?.Text == name);
            Assert.Equal(StarMapScreen.Coordinates(map.Cursor), map.Title);
        }
        void OffAndBack()
        {
            Turn(MenuKeys.Right);
            Turn();   // the keys let go a frame: the next press is a press, not the gestalt repeat's
            Assert.NotEqual(map.UniverseToDisplayX(portal.X), map.UniverseToDisplayX(map.Cursor.X));
            Turn(MenuKeys.Left);
            Turn();
            Assert.Equal((map.UniverseToDisplayX(portal.X), map.UniverseToDisplayY(portal.Y)),
                (map.UniverseToDisplayX(map.Cursor.X), map.UniverseToDisplayY(map.Cursor.Y)));
        }

        // Opened with the autopilot at the portal, closed: the cursor on its pixel, not snapped to it.
        map.Open(t, (5000, 5000), portal, false, false);
        Turn();
        Readout(false);
        var (cursor, title, message) = (map.Cursor, map.Title, map.Message);
        map.PortalOpen = true;
        for (int i = 0; i < 8; ++i)
            Turn();
        Assert.Equal((cursor, title, message), (map.Cursor, map.Title, map.Message));
        OffAndBack();
        Readout(true);

        // Closed with the cursor on it: still named until the cursor moves.
        (cursor, title, message) = (map.Cursor, map.Title, map.Message);
        map.PortalOpen = false;
        for (int i = 0; i < 8; ++i)
            Turn();
        Assert.Equal((cursor, title, message), (map.Cursor, map.Title, map.Message));
        Readout(true);
        OffAndBack();
        Readout(false);
    }

    [Fact]
    public void TheDisplayMapsAsUqmsAtTheEdges()
    {
        var map = new StarMapScreen(StarMap.Load(DataDir), null!, null);
        map.Open(0, (5000, 5000), null, false, false);
        // The farthest zoom: the universe across the 242 by 227 pixels, its middle at (120, 113).
        Assert.Equal(120, map.UniverseToDisplayX(4999));
        Assert.Equal(113, map.UniverseToDisplayY(4999));
        Assert.Equal(0, map.UniverseToDisplayX(0));
        Assert.Equal(241, map.UniverseToDisplayX(9999));
        Assert.Equal(226, map.UniverseToDisplayY(0));
        Assert.Equal(0, map.UniverseToDisplayY(9999));
        Assert.Equal(4999, map.DisplayToUniverseX(120));
        Assert.Equal(20, map.DisplayToUniverseX(0));   // -120 * 10041 / 242, truncated toward zero, from 4999
        Assert.Equal("175.2 : 145.0", StarMapScreen.Coordinates((1752, 1450)));
        Assert.Equal("000.0 : 999.9", StarMapScreen.Coordinates((0, 9999)));
    }
}
