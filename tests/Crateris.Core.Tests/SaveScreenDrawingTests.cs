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
using Crateris.Core.Uqm;
using Crateris.Core.World;
using Crateris.Presentation;
using Xunit;

namespace Crateris.Core.Tests;

/// <summary>
/// The save/load screen (docs/plans/stage-6.md, 6a item 2) against what
/// UQM's own PickGame draws (tests/golden/gameopt-screens.json, recorded by
/// golden/gameopt.c): each scenario's steps go to the port's screen as
/// keys and characters, and every step draws what UQM's drew, call for
/// call (the rectangles it keeps and puts back too), with the flashing
/// highlight in the same place; the saves and loads asked for, and the
/// screen's end and its last slot used, are UQM's. The fonts' widths and
/// the joystick alphabet are the content's. The calls are painted too
/// (<see cref="ScreenRaster"/>), which must take them all.
/// </summary>
[Trait("Topic", "drawing")]
public class SaveScreenDrawingTests
{
    private static readonly JsonElement Root = Golden.Load("gameopt-screens");
    private static readonly JsonElement Recorded = Root.GetProperty("scenarios");
    private static readonly Dictionary<string, int> Leading = new() { ["starcon"] = 11, ["tiny"] = 10, ["micro"] = 15 };

    // races.h's order, as golden_uqm.py's RACES.
    private static readonly string[] Races =
    {
        "ARILOU_SHIP", "CHMMR_SHIP", "HUMAN_SHIP", "ORZ_SHIP", "PKUNK_SHIP", "SHOFIXTI_SHIP", "SPATHI_SHIP", "SUPOX_SHIP",
        "THRADDASH_SHIP", "UTWIG_SHIP", "VUX_SHIP", "YEHAT_SHIP", "MELNORME_SHIP", "DRUUGE_SHIP", "ILWRATH_SHIP", "MYCON_SHIP",
        "SLYLANDRO_SHIP", "UMGAH_SHIP", "URQUAN_SHIP", "ZOQFOTPIK_SHIP", "SYREEN_SHIP", "BLACK_URQUAN_SHIP", "YEHAT_REBEL_SHIP",
        "URQUAN_DRONE_SHIP",
    };

    // sis.h's module numbers, as golden_uqm.py's MODULES.
    private static readonly Dictionary<string, byte> Modules = new()
    {
        ["PLANET_LANDER"] = 0, ["FUSION_THRUSTER"] = 1, ["TURNING_JETS"] = 2, ["CREW_POD"] = 3, ["STORAGE_BAY"] = 4,
        ["FUEL_TANK"] = 5, ["HIGHEFF_FUELSYS"] = 6, ["DYNAMO_UNIT"] = 7, ["SHIVA_FURNACE"] = 8, ["GUN_WEAPON"] = 9,
        ["BLASTER_WEAPON"] = 10, ["CANNON_WEAPON"] = 11, ["TRACKING_SYSTEM"] = 12, ["ANTIMISSILE_DEFENSE"] = 13,
        ["EMPTY"] = ShipModules.EmptyModule,
    };

    private static readonly Dictionary<string, SaveActivity> Activities = new()
    {
        ["IN_LAST_BATTLE"] = SaveActivity.LastBattle, ["IN_HYPERSPACE"] = SaveActivity.Hyperspace,
        ["IN_INTERPLANETARY"] = SaveActivity.Interplanetary, ["IN_QUASISPACE"] = SaveActivity.QuasiSpace,
        ["IN_PLANET_ORBIT"] = SaveActivity.PlanetOrbit, ["IN_STARBASE"] = SaveActivity.Starbase,
    };

    public static IEnumerable<object[]> Scenarios() =>
        Recorded.EnumerateArray().Select(s => new object[] { s.GetProperty("name").GetString()! });

    private static JsonElement Scenario(string name) =>
        Recorded.EnumerateArray().Single(s => s.GetProperty("name").GetString() == name);

    private static int FrameCount(string sheet) => Root.GetProperty("frames").GetProperty(sheet).GetInt32();

    private static URect FrameRect(string sheet, int i)
    {
        var r = Root.GetProperty("rects").GetProperty(sheet)[i].Ints();
        return new URect(r[0], r[1], r[2], r[3]);
    }

    private sealed record Content(UqmFont StarCon, UqmFont Tiny, JoystickAlphabet? Joy);

    private static readonly Lazy<Content> Loaded = new(() => TestContent.With(p =>
    {
        var joy = StringTable.Load(p, "text.joyalpha");
        return new Content(UqmFont.Load(p, "font.starcon"), UqmFont.Load(p, "font.tiny"),
            JoystickAlphabet.Of(Enumerable.Range(0, joy.Count).Select(i => joy[i]).ToList()));
    }));

    // A summary as golden_uqm.py's gameopt_slot gives it; its star (universe units) beside it.
    private static (SaveSummary Summary, (int X, int Y)? Star) Summary(JsonElement s)
    {
        var ship = s.GetProperty("ship");
        int[] date = s.GetProperty("date").Ints(), at = s.GetProperty("at").Ints();
        var drives = ship.GetProperty("drives").Ints();
        var jets = ship.GetProperty("jets").Ints();
        var modules = ship.GetProperty("modules").EnumerateArray().Select(m => m.GetString()!)
            .Select(m => m.StartsWith("BOMB_MODULE_", StringComparison.Ordinal) ? (byte)(14 + (m[^1] - '0')) : Modules[m]).ToArray();
        var state = new ModulesState(
            Enumerable.Range(0, ShipModules.DriveSlotCount).Select(i => drives.Contains(i) ? ShipModules.FusionThruster : ShipModules.EmptyDrive).ToArray(),
            Enumerable.Range(0, ShipModules.JetSlotCount).Select(i => jets.Contains(i) ? ShipModules.TurningJets : ShipModules.EmptyJet).ToArray(),
            modules, 0);
        (int, int)? star = s.GetProperty("star").ValueKind == JsonValueKind.Null ? null
            : (s.GetProperty("star")[0].GetInt32(), s.GetProperty("star")[1].GetInt32());
        var summary = new SaveSummary("game", s.GetProperty("name").GetString()!, null, new List<string>(),
            Activities[s.GetProperty("activity").GetString()!], star is null ? null : 0, null, null, at[0], at[1],
            ship.GetProperty("ship").GetString(), ship.GetProperty("captain").GetString(), ship.GetProperty("crew").GetInt32(),
            ship.GetProperty("fuel").GetUInt32(), ship.GetProperty("ru").GetUInt32(), ship.GetProperty("landers").GetInt32(),
            ship.GetProperty("elements").Ints(), s.GetProperty("bio").GetInt32(), state, s.GetProperty("credits").GetUInt32(),
            s.GetProperty("fleet").EnumerateArray().Select(r => r.GetString()!).ToList(), s.GetProperty("devices").Ints().ToList(),
            s.GetProperty("flags").GetInt32(), date[0], date[1], date[2]);
        return (summary, star);
    }

    // A drawing call as golden/gameopt.c writes it.
    private static string Json(UqmDraw d)
    {
        if (d.Kind is not (UqmDrawKind.Save or UqmDrawKind.Restore))
            return StarbaseScreensTests.Json(d);
        var call = new JsonArray(d.Kind == UqmDrawKind.Save ? "save" : "restore", d.X, d.Y, d.Width, d.Height,
            d.Clip.X, d.Clip.Y, d.Clip.W, d.Clip.H);
        return call.ToJsonString();
    }

    private static SaveKey? Key(string step) => step switch
    {
        "u" => SaveKey.Up, "d" => SaveKey.Down, "l" => SaveKey.Left, "r" => SaveKey.Right, "s" => SaveKey.Select,
        "c" => SaveKey.Cancel, "pu" => SaveKey.PageUp, "pd" => SaveKey.PageDown, "home" => SaveKey.Home, "end" => SaveKey.End,
        "del" => SaveKey.Delete, "bs" => SaveKey.Backspace, "esc" => SaveKey.Escape,
        _ => null,
    };

    /// <summary>
    /// The painter puts a kept rectangle back as it was kept (the last kept
    /// first), within the clip rectangle: the screen under "Saving . . ."
    /// and the space window under the whole screen.
    /// </summary>
    [Fact]
    public void AKeptRectangleIsPutBackAsItWas()
    {
        var raster = new ScreenRaster((s, i) => throw new InvalidOperationException(), f => throw new InvalidOperationException());
        var all = new URect(0, 0, ScreenRaster.Width, ScreenRaster.Height);
        byte[] Pixel(int x, int y) => raster.Rgba.Skip((y * ScreenRaster.Width + x) * 4).Take(3).ToArray();
        raster.Paint(new UqmDraw(UqmDrawKind.Rect, 10, 10, 20, 20, new Crateris.Core.Systems.Rgb(200, 0, 0), Clip: all));
        raster.Paint(new UqmDraw(UqmDrawKind.Save, 0, 0, 100, 100, Clip: all));
        raster.Paint(new UqmDraw(UqmDrawKind.Rect, 0, 0, 100, 100, new Crateris.Core.Systems.Rgb(0, 200, 0), Clip: all));
        raster.Paint(new UqmDraw(UqmDrawKind.Save, 15, 15, 5, 5, Clip: all));
        raster.Paint(new UqmDraw(UqmDrawKind.Rect, 15, 15, 5, 5, new Crateris.Core.Systems.Rgb(0, 0, 200), Clip: all));
        raster.Paint(new UqmDraw(UqmDrawKind.Restore, 15, 15, 5, 5, Clip: all));
        Assert.Equal(new byte[] { 0, 200, 0 }, Pixel(16, 16));
        // The first kept put back within a clip rectangle that leaves its left half out.
        raster.Paint(new UqmDraw(UqmDrawKind.Restore, 0, 0, 100, 100, Clip: new URect(50, 0, 270, 240)));
        Assert.Equal(new byte[] { 0, 200, 0 }, Pixel(20, 20));
        Assert.Equal(new byte[] { 0, 0, 0 }, Pixel(60, 60));
        raster.Paint(new UqmDraw(UqmDrawKind.Rect, 0, 0, 5, 5, new Crateris.Core.Systems.Rgb(9, 9, 9), Clip: all));
        raster.Paint(new UqmDraw(UqmDrawKind.Restore, 0, 0, 5, 5, Clip: all));   // nothing kept: nothing put back
        Assert.Equal(new byte[] { 9, 9, 9 }, Pixel(1, 1));
    }

    /// <summary>
    /// The Load screen's autosaves (the port's: differences.md) are the
    /// first rows of the list, slot 0 right under them, so the page it opens
    /// on shows them: numbered A1, A2..., called "Autosave", the cursor's
    /// lit, and the summary of the one the cursor is on.
    /// </summary>
    [Fact]
    public void TheAutosavesAreTheFirstRowsOfTheLoadScreensList()
    {
        var newest = Summary(Scenario("places").GetProperty("slots").GetProperty("1")).Summary with { Name = "" };
        var older = newest with { Year = 2150 };
        var slots = new SaveSummary?[SaveSlots.SlotCount];
        slots[1] = newest with { Year = 2151 };
        slots[2] = newest with { Name = "Mine" };
        var model = new SaveScreen(false, null, slots, new[] { newest, older }, null);
        var canvas = new UqmCanvas(FrameCount, FrameRect, Leading);
        var screen = new SaveScreenDrawing(canvas, model, new SaveScreenGame(2155, 3, 4, StatusMessageMode.Date, 0, "", ""),
            StarbaseScreensTests.Placeholder, f => throw new InvalidOperationException("no text measured"),
            s => new SummaryPlace("", 0, 0, ""), _ => null, _ => -1, () => (model.Slots, model.Autosaves));
        var lit = Crateris.Core.Systems.Rgb.From15(0x1B, 0x00, 0x1B);
        var unlit = Crateris.Core.Systems.Rgb.From15(0x00, 0x00, 0x14);
        List<UqmDraw> List(int from) => canvas.Drawn.Skip(from)
            .SkipWhile(d => !(d.Kind == UqmDrawKind.Rect && d.Y == UqmCanvas.SisOrgY + 160)).ToList();
        (string?, Crateris.Core.Systems.Rgb)[] Page(int cursor) => new[]
        {
            ("A1", "{gs:414} 09\u00b72156: Autosave"), ("A2", "{gs:414} 09\u00b72150: Autosave"), ("00", "{gs:457}"),
            ("01", "{gs:414} 09\u00b72151: {gs:458}"), ("02", "{gs:414} 09\u00b72156: Mine"),
        }.SelectMany((r, i) => new (string?, Crateris.Core.Systems.Rgb)[] { (r.Item1, i == cursor ? lit : unlit), (r.Item2, i == cursor ? lit : unlit) }).ToArray();
        (string?, Crateris.Core.Systems.Rgb)[] Texts(int from) =>
            List(from).Where(d => d.Kind == UqmDrawKind.Text).Select(d => ((string?)d.Text, d.Color)).ToArray();
        screen.Open();
        Assert.Equal(Page(0), Texts(0));
        Assert.Equal(10, List(0).Count(d => d.Kind == UqmDrawKind.Outline));
        int from = canvas.Drawn.Count;
        Assert.Equal(SaveScreenResult.Moved, screen.Press(SaveKey.Down));
        Assert.Equal(Page(1), Texts(from));
        // The summary is the older one's: its date in the status area.
        Assert.Contains(canvas.Drawn.Skip(from), d => d.Kind == UqmDrawKind.Text && d.Text == "{gs:414} 09\u00b72150");
        // On to slot 0 on the same page, and past slot 2 to the next.
        from = canvas.Drawn.Count;
        screen.Press(SaveKey.Down);
        Assert.Equal(SavePick.Slot(0), model.Cursor);
        Assert.Equal(Page(2), Texts(from));
        from = canvas.Drawn.Count;
        screen.Press(SaveKey.Right);
        Assert.Equal(SavePick.Slot(5), model.Cursor);
        Assert.Equal(new[] { "03", "04", "05", "06", "07" }, Texts(from).Where((_, i) => i % 2 == 0).Select(t => t.Item1));
        // The last page has what's left: 52 rows, two on it.
        from = canvas.Drawn.Count;
        screen.Press(SaveKey.Left);
        screen.Press(SaveKey.Left);
        from = canvas.Drawn.Count;
        screen.Press(SaveKey.Up);
        Assert.Equal(SavePick.Slot(49), model.Cursor);
        Assert.Equal(new[] { "48", "49" }, Texts(from).Where((_, i) => i % 2 == 0).Select(t => t.Item1));
    }

    /// <summary>
    /// The summary's status line as the game is now: a date set after the
    /// screen opened is the one drawn when the cursor moves onto a save.
    /// </summary>
    [Fact]
    public void TheSummarysStatusLineDrawsTheGameAsItIsNow()
    {
        var save = Summary(Scenario("places").GetProperty("slots").GetProperty("1")).Summary;
        var slots = new SaveSummary?[SaveSlots.SlotCount];
        slots[1] = save;
        var model = new SaveScreen(false, SavePick.Slot(0), slots, null, null);
        var canvas = new UqmCanvas(FrameCount, FrameRect, Leading);
        var screen = new SaveScreenDrawing(canvas, model, new SaveScreenGame(2155, 3, 4, StatusMessageMode.Date, 0, "", ""),
            StarbaseScreensTests.Placeholder, f => throw new InvalidOperationException("no text measured"),
            s => new SummaryPlace("", 0, 0, ""), _ => null, _ => -1, () => (model.Slots, model.Autosaves));
        screen.Open();
        screen.Game = screen.Game with { Year = 2157, Month = 9, Day = 21 };
        int from = canvas.Drawn.Count;
        Assert.Equal(SaveScreenResult.Moved, screen.Press(SaveKey.Down));
        var texts = canvas.Drawn.Skip(from).Where(d => d.Kind == UqmDrawKind.Text).Select(d => d.Text).ToList();
        Assert.Contains(texts, t => t.EndsWith(" 21\u00b72157", StringComparison.Ordinal));
        Assert.DoesNotContain(texts, t => t.EndsWith(" 04\u00b72155", StringComparison.Ordinal));
    }

    /// <summary>
    /// The game under the screen as it is now (the world runs on under it):
    /// a date set after the screen opened is the one the naming line draws.
    /// </summary>
    [ContentFact]
    public void TheNamingLineDrawsTheGameAsItIsNow()
    {
        var content = Loaded.Value;
        var model = new SaveScreen(true, SavePick.Slot(0), new SaveSummary?[SaveSlots.SlotCount], null, content.Joy);
        var canvas = new UqmCanvas(FrameCount, FrameRect, Leading);
        var screen = new SaveScreenDrawing(canvas, model, new SaveScreenGame(2155, 3, 4, StatusMessageMode.Date, 0, "", ""),
            StarbaseScreensTests.Placeholder, f => f == "starcon" ? content.StarCon : content.Tiny,
            s => new SummaryPlace("", 0, 0, ""), _ => null, _ => -1, () => (model.Slots, model.Autosaves));
        screen.Open();
        screen.Game = screen.Game with { Year = 2157, Month = 9, Day = 21 };
        int from = canvas.Drawn.Count;
        screen.Press(SaveKey.Select);
        Assert.Equal(SaveScreenState.Naming, model.State);
        var texts = canvas.Drawn.Skip(from).Where(d => d.Kind == UqmDrawKind.Text).Select(d => d.Text).ToList();
        Assert.Contains(texts, t => t.Contains("21\u00b72157", StringComparison.Ordinal));
        Assert.DoesNotContain(texts, t => t.Contains("2155", StringComparison.Ordinal));
    }

    /// <summary>
    /// The port's screen, step by step as UQM's: each step's drawing calls
    /// are UQM's, the flashing highlight where UQM's was, and the saves,
    /// loads and the screen's end (with the last slot used) as UQM's were.
    /// </summary>
    [ContentTheory]
    [MemberData(nameof(Scenarios))]
    public void DrawsWhatUqmDraws(string name)
    {
        var sc = Scenario(name);
        var content = Loaded.Value;
        var slots = new SaveSummary?[SaveSlots.SlotCount];
        var stars = new (int X, int Y)?[SaveSlots.SlotCount];
        var planets = new string[SaveSlots.SlotCount];
        foreach (var slot in sc.GetProperty("slots").EnumerateObject())
        {
            int n = int.Parse(slot.Name);
            (slots[n], stars[n]) = Summary(slot.Value);
            planets[n] = slot.Value.GetProperty("planet").GetString()!;
        }
        var (written, writtenStar) = Summary(sc.GetProperty("game"));
        int[] date = sc.GetProperty("date").Ints();
        var game = new SaveScreenGame(date[0], date[1], date[2],
            sc.GetProperty("mode").GetInt32() == 0 ? StatusMessageMode.Date : StatusMessageMode.ResourceUnits,
            sc.GetProperty("bomb").GetInt32(), "{flagship}", "{commander}");
        bool saveOk = sc.GetProperty("save_ok").GetInt32() != 0, loadOk = sc.GetProperty("load_ok").GetInt32() != 0;
        var last = SavePick.Slot(sc.GetProperty("last").GetInt32());
        var steps = sc.GetProperty("steps").EnumerateArray().Select(s => s.GetString()!).ToArray();
        var drawn = sc.GetProperty("drawn").EnumerateArray().ToArray();
        var flash = sc.GetProperty("flash").EnumerateArray().ToArray();
        var painter = new ScreenRaster((s, i) => new SpriteImage(1, 1, 0, 0, new byte[4]),
            f => f == "starcon" ? content.StarCon : content.Tiny);

        // FindStar over the slots' stars, as golden/gameopt.c's.
        SummaryPlace Place(SaveSummary s)
        {
            int i = Array.FindIndex(slots, x => ReferenceEquals(x, s));
            var star = stars[i];
            bool system = s.Activity is SaveActivity.LastBattle or SaveActivity.Interplanetary or SaveActivity.PlanetOrbit
                or SaveActivity.Starbase;
            return system && star is { } p ? new SummaryPlace("{cluster}", p.X, p.Y, planets[i])
                : new SummaryPlace("", Units.LogXToUniverse(s.LogX), Units.LogYToUniverse(s.LogY), planets[i]);
        }

        SaveScreenDrawing? screen = null;
        var canvas = new UqmCanvas(FrameCount, FrameRect, Leading);
        for (int k = 0; k < steps.Length; ++k)
        {
            string step = steps[k];
            int from = canvas.Drawn.Count;
            var events = new List<string>();
            if (step is "save" or "load")
            {
                Assert.True(screen is null || screen.Screen.State == SaveScreenState.Closed, $"{name}: step {k} opens a screen over one");
                var model = new SaveScreen(step == "save", last, slots, null, content.Joy);
                screen = new SaveScreenDrawing(canvas, model, game, StarbaseScreensTests.Placeholder,
                    f => f == "starcon" ? content.StarCon : content.Tiny, Place, StarbaseScreensTests.TestRace,
                    race => Array.IndexOf(Races, race), () => (slots, Array.Empty<SaveSummary>()));
                screen.Open();
            }
            else
            {
                Assert.NotNull(screen);
                var r = screen!.Press(Key(step), step.StartsWith("ch:", StringComparison.Ordinal)
                    ? char.ConvertFromUtf32(Convert.ToInt32(step[3..], 16)) : null);
                if (r == SaveScreenResult.Save)
                {
                    var (pick, typed) = screen.Screen.Pending;
                    events.Add(new JsonArray("saved", pick.Index, typed).ToJsonString());
                    if (screen.Saved(saveOk) == SaveScreenResult.Closed)
                    {
                        slots[pick.Index] = written with { Name = SaveSummary.FitName(typed) };
                        stars[pick.Index] = writtenStar;
                        planets[pick.Index] = sc.GetProperty("game").GetProperty("planet").GetString()!;
                    }
                }
                else if (r == SaveScreenResult.Load)
                {
                    events.Add(new JsonArray("loaded", screen.Screen.Pending.Pick.Index).ToJsonString());
                    screen.Loaded(loadOk);
                }
            }
            if (screen!.Screen.State == SaveScreenState.Closed)
            {
                events.Add(new JsonArray("done", screen.Screen.Success ? 1 : 0, screen.Screen.LastUsed!.Value.Index).ToJsonString());
                last = screen.Screen.LastUsed!.Value;
            }
            // UQM's calls, its saves, loads and end taken out to check apart.
            var want = drawn[k].EnumerateArray().Select(e => JsonNode.Parse(e.GetRawText())!.ToJsonString()).ToList();
            var wantEvents = want.Where(w => w.StartsWith("[\"saved\"", StringComparison.Ordinal)
                || w.StartsWith("[\"loaded\"", StringComparison.Ordinal) || w.StartsWith("[\"done\"", StringComparison.Ordinal)).ToList();
            want = want.Where(w => !wantEvents.Contains(w)).ToList();
            var got = canvas.Drawn.Skip(from).Select(Json).ToList();
            for (int i = 0; i < Math.Max(want.Count, got.Count); ++i)
                Assert.True(i < want.Count && i < got.Count && want[i] == got[i],
                    $"{name}, step {k} ({step}), call {i}:\n UQM  {(i < want.Count ? want[i] : "(none)")}\n port {(i < got.Count ? got[i] : "(none)")}");
            Assert.Equal(wantEvents, events);
            var f = flash[k];
            URect? wantFlash = f.ValueKind == JsonValueKind.Null ? null : new URect(f[0].GetInt32(), f[1].GetInt32(), f[2].GetInt32(), f[3].GetInt32());
            Assert.True(Nullable.Equals(wantFlash, screen.Flash), $"{name}, step {k} ({step}): the highlight is {screen.Flash}, UQM's {wantFlash}");
            painter.Paint(canvas.Drawn.Skip(from));
        }
    }
}
