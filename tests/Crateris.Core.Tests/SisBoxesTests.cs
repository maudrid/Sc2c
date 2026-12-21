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
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// The SIS boxes (stage 6b item 6) against what UQM's own sis.c draws
/// (tests/golden/sis-boxes.json, golden/sisboxes.c): the title, the
/// coordinates, the message in its normal and editing states with the
/// flash, the status message and the date, and DrawAutoPilotMessage's
/// blink through its colours (<see cref="SisBoxes"/>, <see cref="AutopilotMessage"/>);
/// the callers' sequences (<see cref="FlightBoxes"/>' event methods) step
/// for step; and <see cref="FlightBoxes.Frame"/>, driven by states a frame
/// at a time, drawing what the recorded sequences drew.
/// </summary>
[Trait("Topic", "drawing")]
public class SisBoxesTests
{
    private static readonly Lazy<JsonElement> Root = new(() => Golden.Load("sis-boxes"));

    public static IEnumerable<object[]> Scenarios() =>
        Root.Value.GetProperty("scenarios").EnumerateArray().Select(s => new object[] { s.GetProperty("name").GetString()! });

    private static JsonElement Scenario(string name) =>
        Root.Value.GetProperty("scenarios").EnumerateArray().Single(s => s.GetProperty("name").GetString() == name);

    private static readonly Lazy<UqmFont> Tiny = new(() => TestContent.With(p => UqmFont.Load(p, "font.tiny")));

    private static string Gs(int i) => $"{{gs:{i}}}";

    private static UqmCanvas Canvas() => new(_ => 1, (_, _) => default, BattleDrawTests.Leading);

    private static string Unhex(string hex) => hex == "-" ? "" : System.Text.Encoding.UTF8.GetString(Convert.FromHexString(hex));

    // GLOBAL_SIS (PlanetName): utf8StringCopy into SIS_NAME_SIZE bytes, as Names' planet names are cut.
    private static string SisName(string hex)
    {
        var bytes = hex == "-" ? Array.Empty<byte>() : Convert.FromHexString(hex);
        return System.Text.Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, Names.SisNameSize - 1));
    }

    private static List<string> Want(JsonElement drawn) =>
        drawn.EnumerateArray().Select(e => JsonNode.Parse(e.GetRawText())!.ToJsonString()).ToList();

    private static void Same(List<string> want, IEnumerable<UqmDraw> got, string where)
    {
        var g = got.Select(StarbaseScreensTests.Json).ToList();
        for (int i = 0; i < Math.Max(want.Count, g.Count); ++i)
            Assert.True(i < want.Count && i < g.Count && want[i] == g[i],
                $"{where}, call {i}:\n UQM  {(i < want.Count ? want[i] : "(none)")}\n port {(i < g.Count ? g[i] : "(none)")}");
    }

    private static JsonNode? FlashJson(URect? r) => r is URect f ? new JsonArray(f.X, f.Y, f.W, f.H) : null;

    /// <summary>The game's state as golden/sisboxes.c keeps it between steps.</summary>
    private sealed class State
    {
        public long Now;
        public int Act = 3, Side, Fuel = 100, Crew = 1, Month = 2, Day = 17, Year = 2155;
        public bool Abort;
        public (short X, short Y)? Autopilot;
        public string Planet = "";

        public SisPlace Place => Act switch
        {
            3 => Side > 1 ? SisPlace.QuasiSpace : SisPlace.Hyperspace,
            4 => SisPlace.System,
            1 => SisPlace.LastBattle,
            _ => SisPlace.Other,
        };

        public string PlaceMessage => SisBoxes.PlaceMessage(Place, "{cluster}", Gs);
        public bool CanDraw => !Abort && Crew != 0xFFFF;
    }

    private static (short, short) Point(string a, string b) => (short.Parse(a), short.Parse(b));

    /// <summary>Each step drawn by the port's own functions as golden/sisboxes.c's calls UQM's, call for call.</summary>
    [ContentTheory]
    [MemberData(nameof(Scenarios))]
    public void EachStepDrawsWhatUqmsDrew(string name)
    {
        var sc = Scenario(name);
        var steps = sc.GetProperty("steps").EnumerateArray().Select(s => s.GetString()!).ToList();
        var drawn = sc.GetProperty("drawn").EnumerateArray().ToList();
        var flashes = sc.GetProperty("flash").EnumerateArray().ToList();
        var rets = sc.GetProperty("ret").EnumerateArray().ToList();
        var st = new State();
        var boxes = new FlightBoxes(Gs, Tiny.Value);
        URect? flash = null;
        var raster = BattleDrawTests.Pics.Value.Raster();
        // One canvas, as UQM's contexts keep their colours from step to step (DSME_MYCOLOR draws in the last one set).
        var c = Canvas();
        for (int i = 0; i < steps.Count; ++i)
        {
            c.Drawn.Clear();
            string step = steps[i];
            var a = step.Split(':');
            bool? ret = null;
            switch (a[0])
            {
                case "t": st.Now = long.Parse(a[1]); break;
                case "act": st.Act = int.Parse(a[1]); break;
                case "side": st.Side = int.Parse(a[1]); break;
                case "abort": st.Abort = a[1] == "1"; break;
                case "auto": st.Autopilot = a[1] == "-" ? null : Point(a[1], a[2]); break;
                case "fuel": st.Fuel = int.Parse(a[1]); break;
                case "crew": st.Crew = int.Parse(a[1]); break;
                case "date": (st.Month, st.Day, st.Year) = (int.Parse(a[1]), int.Parse(a[2]), int.Parse(a[3])); break;
                case "planet": st.Planet = SisName(a[1]); break;
                case "title": SisBoxes.Title(c, Unhex(a[1])); break;
                case "coords": SisBoxes.HyperCoords(c, Point(a[1], a[2])); break;
                case "msg": SisBoxes.Message(c, a[1] == "-" ? st.PlaceMessage : Unhex(a[1])); break;
                case "msgex":
                {
                    int flags = int.Parse(a[4]);
                    ret = SisBoxes.MessageEx(c, Tiny.Value, Unhex(a[1]), int.Parse(a[2]), int.Parse(a[3]),
                        (SisMessageFlags)(flags & 7), ref flash, myColor: (flags & 8) != 0);
                    break;
                }
                case "status": SisBoxes.Status(c, a[1] == "-" ? SisBoxes.Date(st.Month, st.Day, st.Year, Gs) : Unhex(a[1])); break;
                case "pilot": boxes.Blink.Draw(c, st.Now, st.Autopilot is not null, st.Fuel == 0, st.CanDraw, st.PlaceMessage, Gs); break;
                case "reset": boxes.Blink.Reset(); break;
                case "enter-hyper":
                    st.Act = 3;
                    boxes.EnterHyperspace(c, st.PlaceMessage, st.Autopilot is not null);
                    break;
                case "enter-system":
                    st.Act = 4;
                    boxes.EnterSystem(c, st.PlaceMessage, Point(a[1], a[2]));
                    break;
                case "enter-inner":
                    st.Act = 4;
                    boxes.EnterInner(c, st.PlaceMessage, st.Planet);
                    break;
                case "return": boxes.Return(c, st.PlaceMessage, Point(a[1], a[2]), st.Act == 3); break;
                case "return-inner": boxes.ReturnInner(c, st.PlaceMessage, st.Planet); break;
                case "enter-orbit": boxes.EnterOrbit(c, st.PlaceMessage, st.Planet); break;
                case "frame-hyper":
                    boxes.HyperFrame(c, st.Now, Point(a[1], a[2]), st.Autopilot is not null, st.Fuel == 0, st.CanDraw, st.PlaceMessage);
                    break;
                case "outer": boxes.Outer(c, Point(a[1], a[2])); break;
                case "inner": boxes.Inner(c, st.Planet); break;
                case "map-close": boxes.MapClosed(c, Point(a[1], a[2]), st.PlaceMessage, st.Month, st.Day, st.Year); break;
                case "map-close-outer":
                    boxes.MapClosed(c, Point(a[1], a[2]), st.PlaceMessage, st.Month, st.Day, st.Year);
                    boxes.Outer(c, Point(a[1], a[2]));
                    break;
                case "map-close-inner":
                    boxes.MapClosed(c, Point(a[1], a[2]), st.PlaceMessage, st.Month, st.Day, st.Year);
                    boxes.Inner(c, st.Planet);
                    break;
                case "map-close-orbit":
                    boxes.MapClosed(c, Point(a[1], a[2]), st.PlaceMessage, st.Month, st.Day, st.Year);
                    boxes.EnterOrbit(c, st.PlaceMessage, st.Planet);
                    break;
                case "leave-orbit": boxes.LeaveOrbit(c, st.Planet); break;
                case "leave": flash = null; break;   // starcon.c:288 (FlightBoxes.Frame's None, FramesWithTheMapInASystem)
                case "day": boxes.Day(c, st.Month, st.Day, st.Year); break;
                default: throw new InvalidOperationException($"step {step}");
            }
            string where = $"{name}, step {i} ({step})";
            Same(Want(drawn[i]), c.Drawn, where);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(flashes[i].GetRawText()), FlashJson(flash)), $"{where}: the flash");
            Assert.True(rets[i].ValueKind == JsonValueKind.Null ? ret is null : ret == (rets[i].GetInt32() == 1), $"{where}: the result");
            // The painter takes every call the boxes make (the same calls give the same picture).
            raster.Paint(c.Drawn);
        }
    }

    private static FlightBoxState Hyper(short x, short y, bool auto = false, bool noFuel = false, int day = 9,
        StarMapReadout? map = null) =>
        new(FlightView.Hyperspace, (x, y), "{cluster}", "", auto, noFuel, false, 3, day, 2155, map);

    // Frame driven by states, each frame's calls the recorded steps' (by index) one after another, and the flash
    // after it the last of those steps' (UQM's after the step).
    private static void Frames(string name, params (FlightBoxState State, long Now, int[] Steps)[] frames)
    {
        var drawn = Scenario(name).GetProperty("drawn").EnumerateArray().ToList();
        var flashes = Scenario(name).GetProperty("flash").EnumerateArray().ToList();
        var boxes = new FlightBoxes(Gs, TestContent.PackagePath is null ? null : Tiny.Value);
        foreach (var (state, now, steps) in frames)
        {
            var c = Canvas();
            boxes.Frame(c, state, now);
            Same(steps.SelectMany(i => Want(drawn[i])).ToList(), c.Drawn, $"{name}, the frame at {now}");
            if (steps.Length > 0)
                Assert.True(JsonNode.DeepEquals(JsonNode.Parse(flashes[steps[^1]].GetRawText()), FlashJson(boxes.Flash)),
                    $"{name}, the frame at {now}: the flash {FlashJson(boxes.Flash)?.ToJsonString() ?? "null"}");
        }
    }

    /// <summary>
    /// Into hyperspace from a screen of its own: the boxes drawn afresh,
    /// the title as the ship moves, the blink once the autopilot's set, the
    /// message back as it's cleared, a new day, the star map's readout (and
    /// nothing else) while it's open, and its end.
    /// </summary>
    [ContentFact]
    public void FramesInHyperspaceDrawAsUqmsCallersDo()
    {
        var map1 = new StarMapReadout("123.4 : 567.8", new SisMessage("", 0, 0, SisMessageFlags.SetFlash), "Fuel: 1.5", true);
        var map2 = map1 with { Message = new SisMessage("Alp", 3, -1, SisMessageFlags.ClearFlash), Flashing = false };
        Frames("flight-hyperspace",
            (Hyper(1000, 2000), 0, new[] { 1, 2, 3, 5 }),
            (Hyper(1000, 2000), 30, new[] { 7 }),
            (Hyper(1001, 2000), 60, new[] { 9 }),
            (Hyper(1001, 1999), 70, new[] { 11 }),
            (Hyper(1002, 1998, auto: true), 90, new[] { 14 }),
            (Hyper(1002, 1998, auto: true), 120, new[] { 16 }),
            (Hyper(1003, 1997, auto: true), 153, new[] { 18 }),
            (Hyper(1004, 1996, auto: true), 216, new[] { 20 }),
            (Hyper(1004, 1996), 240, new[] { 23 }),
            (Hyper(1004, 1996), 279, new[] { 25 }),
            (Hyper(1004, 1996, day: 10), 285, new[] { 27, 29 }),
            (Hyper(1004, 1996, day: 10, map: map1), 286, new[] { 30, 31, 32 }),
            (Hyper(1004, 1996, day: 10, map: map2), 287, new[] { 33 }),
            (Hyper(1004, 1996, day: 10, map: map2), 288, Array.Empty<int>()),
            (Hyper(1004, 1996, noFuel: true, day: 10), 300, new[] { 34, 37 }),
            (Hyper(1004, 1996, noFuel: true, day: 10), 363, new[] { 39 }));
    }

    /// <summary>
    /// On the autopilot from hyperspace into a system, to a planet's inner
    /// system and out, and back into hyperspace: the system's boxes on
    /// entering, the titles at the transitions, the blink going on.
    /// </summary>
    [Fact]
    public void FramesIntoASystemAndOutDrawAsUqmsCallersDo()
    {
        FlightBoxState S(FlightView view, short x, short y) =>
            new(view, (x, y), "{cluster}", "Planet Q", true, false, false, 2, 17, 2155);
        Frames("flight-autopilot-into-a-system",
            (S(FlightView.Hyperspace, 1700, 1400), 1, new[] { 2, 3, 4, 6 }),
            (S(FlightView.Hyperspace, 1720, 1420), 64, new[] { 8 }),
            (S(FlightView.OuterSystem, 1752, 1450), 100, new[] { 11 }),
            (S(FlightView.OuterSystem, 1752, 1450), 164, new[] { 15 }),
            (S(FlightView.InnerSystem, 1752, 1450), 170, new[] { 16 }),
            (S(FlightView.InnerSystem, 1752, 1450), 227, new[] { 20 }),
            (S(FlightView.OuterSystem, 1752, 1450), 300, new[] { 21, 23 }),
            (S(FlightView.Hyperspace, 1750, 1460), 401, new[] { 25, 27 }),
            (S(FlightView.Hyperspace, 1749, 1461), 463, new[] { 29 }));
    }

    /// <summary>
    /// The map in a system's outer view, a planet's inner system and orbit
    /// (stage 6b item 6's review round 1): each menu's redraw after the
    /// map's end (the outer view's coordinates again, the inner system's
    /// planet, orbit's message and planet, none for orbit left on the
    /// autopilot, whose leaving draws the planet's name); the search's
    /// flash stopped at its end though the turn's last message doesn't
    /// say so; an activity's end stopping the flash.
    /// </summary>
    [ContentFact]
    public void FramesWithTheMapInASystemDrawAsUqmsCallersDo()
    {
        FlightBoxState S(FlightView view, bool auto = false, StarMapReadout? map = null) =>
            new(view, (1752, 1450), "{cluster}", "Planet Q", auto, false, false, 2, 17, 2155, map);
        var search = new StarMapReadout("123.4 : 567.8", new SisMessage("", 0, 0, SisMessageFlags.SetFlash), "Fuel: 1.5", true);
        var found = search with { Message = new SisMessage("Alpha", -1, -1, SisMessageFlags.None), Flashing = false };
        var orbitMap = new StarMapReadout("111.1 : 222.2", null, null);
        var again = new StarMapReadout(null, new SisMessage("", 0, 0, SisMessageFlags.SetFlash), null, true);
        Frames("flight-map-in-a-system",
            (S(FlightView.OuterSystem), 0, new[] { 3, 4, 5, 6 }),
            (S(FlightView.OuterSystem, map: search), 50, new[] { 7, 8, 9 }),
            (S(FlightView.OuterSystem, map: found), 60, new[] { 11 }),
            (S(FlightView.OuterSystem), 100, new[] { 13, 14 }),
            (S(FlightView.InnerSystem), 200, new[] { 16, 17 }),
            (S(FlightView.InnerSystem, map: found), 250, new[] { 18, 19, 20 }),
            (S(FlightView.InnerSystem), 300, new[] { 22, 23 }),
            (S(FlightView.Orbit), 350, new[] { 24 }),
            (S(FlightView.Orbit, map: orbitMap), 400, new[] { 25 }),
            (S(FlightView.Orbit), 450, new[] { 26 }),
            (S(FlightView.Orbit, map: orbitMap), 500, new[] { 27 }),
            // The map closed in orbit with the autopilot set: UQM's menu leaves orbit with no orbit's redraw (step 29);
            // the port draws it all the same (the host may not take the autopilot, reading (ht)), map-close-orbit's
            // calls (step 26), then leaving's title (31), the picture UQM's.
            (S(FlightView.Orbit, auto: true), 550, new[] { 26 }),
            (S(FlightView.InnerSystem, auto: true), 600, new[] { 31, 32 }),
            (S(FlightView.InnerSystem, auto: true, map: again), 650, new[] { 33 }),
            (S(FlightView.None), 700, new[] { 34 }));
    }

    /// <summary>
    /// The map closed in orbit with the autopilot in the snapshot while the
    /// ship stays in orbit (stage 6b item 6's review round 2): a guest's
    /// clear not yet echoed by the host (Enter on its own place, then Esc),
    /// or a Closed the host refused (its pause, a story's): the title is
    /// orbit's again, not the map's coordinates, whether the autopilot then
    /// goes or stays.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheMapClosedInOrbitWithAnAutopilotLeavesOrbitsTitleIfTheShipStays(bool autopilotStays)
    {
        var gs = (Func<int, string>)Gs;
        FlightBoxState S(bool auto, StarMapReadout? map = null) =>
            new(FlightView.Orbit, (2000, 2000), "{cluster}", "World", auto, false, false, 2, 29, 2156, map);
        var boxes = new FlightBoxes(gs);
        var c = Canvas();
        boxes.Frame(c, S(false), 0);
        boxes.Frame(c, S(true, new StarMapReadout("111.1 : 222.2", null, null)), 10);
        c.Drawn.Clear();
        boxes.Frame(c, S(true), 20);   // the map closed, the autopilot still in the snapshot
        boxes.Frame(c, S(autopilotStays), 30);
        boxes.Frame(c, S(autopilotStays), 40);
        var titles = c.Drawn.Where(d => d.Kind == UqmDrawKind.Text && d.Clip.Equals(SisBoxes.TitleRect)).ToList();
        Assert.Equal("World", titles[^1].Text);
        var messages = c.Drawn.Where(d => d.Kind == UqmDrawKind.Text && d.Clip.Equals(SisBoxes.MessageRect)).ToList();
        Assert.Equal("{cluster}", messages[^1].Text);
    }

    /// <summary>
    /// A screen of its own (None) draws nothing; coming back draws the boxes
    /// afresh; orbit draws its boxes and no blink, and leaving it for the
    /// inner system draws the planet's name (DrawInnerSystem's title).
    /// </summary>
    [Fact]
    public void OrbitAndScreensOfTheirOwn()
    {
        var gs = (Func<int, string>)Gs;
        FlightBoxState S(FlightView view, bool auto = true) =>
            new(view, (2000, 2000), "{cluster}", "World", auto, false, false, 2, 29, 2156);
        var boxes = new FlightBoxes(gs);
        var c = Canvas();
        boxes.Frame(c, S(FlightView.None), 0);
        Assert.Empty(c.Drawn);
        boxes.Frame(c, S(FlightView.Orbit), 0);
        var want = Canvas();
        var expect = new FlightBoxes(gs);
        expect.ReturnInner(want, "{cluster}", "World");
        expect.Day(want, 2, 29, 2156);
        expect.EnterOrbit(want, "{cluster}", "World");
        Assert.Equal(want.Drawn, c.Drawn);
        c.Drawn.Clear();
        boxes.Frame(c, S(FlightView.Orbit), 500);
        Assert.Empty(c.Drawn);   // no blink in orbit
        boxes.Frame(c, S(FlightView.InnerSystem), 600);
        want = Canvas();
        expect.LeaveOrbit(want, "World");   // the system reloaded: DrawInnerSystem's title
        new AutopilotMessage().Draw(want, 600, true, false, true, "{cluster}", gs);
        Assert.Equal(want.Drawn, c.Drawn);
        c.Drawn.Clear();
        boxes.Frame(c, S(FlightView.None), 700);
        boxes.Frame(c, S(FlightView.None), 800);
        Assert.Empty(c.Drawn);
    }

    /// <summary>A lost flagship's boxes don't blink (CrewEnlisted ~0), and the colour moves on meanwhile.</summary>
    [Fact]
    public void ALostFlagshipDoesntBlink()
    {
        var blink = new AutopilotMessage();
        var c = Canvas();
        blink.Draw(c, 0, true, false, false, "x", Gs);
        Assert.Empty(c.Drawn);
        Assert.Equal(1, blink.Cycle);
        blink.Draw(c, 63, true, false, true, "x", Gs);
        Assert.Contains(c.Drawn, d => d.Kind == UqmDrawKind.Text && d.Color == SisBoxes.AutopilotColors[1]);
    }

    /// <summary>
    /// The joystick's search emptied (OnStarNameChange: an empty text with
    /// the block cursor): UQM's block is as wide as an unset byte of its
    /// deltas (not recorded: it varies); the port's is an insertion line
    /// where UQM's empty text puts its cursor.
    /// </summary>
    [ContentFact]
    public void AnEmptySearchsBlockCursorIsALine()
    {
        var c = Canvas();
        URect? flash = null;
        Assert.True(SisBoxes.MessageEx(c, Tiny.Value, "", 0, -1,
            SisMessageFlags.SetFlash | SisMessageFlags.BlockCursor, ref flash));
        // The line cursor's place without the block (the recording's "msgex:-:0:-1:2"): 2 into the box.
        Assert.Contains(c.Drawn, d => d.Kind == UqmDrawKind.Rect && d.X == SisBoxes.MessageRect.X + 2 && d.Width == 1 && d.Height == SisBoxes.MessageRect.H);
        Assert.Equal(SisBoxes.MessageRect, flash);
    }

    /// <summary>The boxes' places are units.h's, as the recording's clip rectangles have them.</summary>
    [Fact]
    public void TheBoxesAreWhereUqmsAre()
    {
        Assert.Equal(new URect(193, 2, 55, 7), SisBoxes.TitleRect);
        Assert.Equal(new URect(8, 2, 171, 7), SisBoxes.MessageRect);
        Assert.Equal(new URect(258, 130, 60, 7), SisBoxes.StatusRect);
        Assert.Equal(63, AutopilotMessage.BlinkRate);
        Assert.Equal(StarMapText.SisMessageWidth, SisBoxes.MessageWidth);
    }
}
