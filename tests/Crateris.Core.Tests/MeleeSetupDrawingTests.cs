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
using Crateris.Core.Melee;
using Crateris.Core.Session;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// Super Melee's setup screen's drawing (stage 6d item 4) against UQM's own
/// Melee () and the code it draws with, call for call
/// (tests/golden/melee-menu-draw.json, tools/extract/golden/meleemenu.c
/// with RECORD_DRAW): every turn of melee-menu.json's runs, and of runs with
/// a guest's side and with changes from elsewhere. Where the port's own
/// differs on purpose: "Saving . . ." stays up until the next turn; the pick
/// is drawn in place, where UQM stamps the picture it made of it. Then
/// what UQM has no case of: a change from elsewhere while the pick, Load's
/// list or a save problem's box is up. And the whole of it painted with the
/// content's pictures.
/// </summary>
[Trait("Topic", "melee")]
public sealed class MeleeSetupDrawingTests : IDisposable
{
    private const int Frame = 28;   // a turn of the recording's

    private static readonly JsonElement Drawn = Golden.Load("melee-menu-draw"), Menu = MeleeSetupScreenTests.Recorded;
    private static readonly string[] Calls = Drawn.GetProperty("calls").EnumerateArray().Select(Words).ToArray();
    private static readonly int[][] Groups = Drawn.GetProperty("groups").EnumerateArray().Select(g => g.Ints()).ToArray();
    private static readonly JsonElement[] Pick = Drawn.GetProperty("pick").EnumerateArray().ToArray();
    private static readonly Dictionary<string, int> Leading = new() { ["starcon"] = 11, ["tiny"] = 10, ["micro"] = 15 };
    private static readonly UqmFont Font = InventedFont();

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "crateris-melee-draw-" + Guid.NewGuid().ToString("N"));

    public MeleeSetupDrawingTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    // The recorder's font (MeleeSetupScreenTests.Width), 8 high from 7 above the baseline, the spacing in both.
    private static UqmFont InventedFont() => UqmFont.FromFiles(Enumerable.Range(0x20, 0x5F).Append(0xE9).Select(c =>
    {
        byte width = c switch { 'W' => 11, 'i' => 4, _ => 5 };
        return ($"{c:x5}.png", (Func<byte[]>)(() => PresentationTests.PngBytes(width, 7, 2, new byte[7 * (1 + 3 * width)])));
    }));

    // A call's JSON as StarbaseScreensTests.Json has it.
    private static string Words(JsonElement call) => JsonNode.Parse(call.GetRawText())!.ToJsonString();

    private static string Words(UqmDraw d)
    {
        if (d.Kind is UqmDrawKind.Save or UqmDrawKind.Restore)
            return new JsonArray(d.Kind == UqmDrawKind.Save ? "save" : "restore", d.X, d.Y, d.Width, d.Height,
                d.Clip.X, d.Clip.Y, d.Clip.W, d.Clip.H).ToJsonString();
        var call = JsonNode.Parse(StarbaseScreensTests.Json(d))!.AsArray();
        if (d.Kind == UqmDrawKind.Text)
        {
            Assert.Equal(-1, d.Effect);
            call.RemoveAt(10);
            if (d.Count >= d.Text.EnumerateRunes().Count())
                call[5] = -1;   // all of it, as the recorder has it
        }
        return call.ToJsonString();
    }

    /// <summary>A turn's calls as UQM made them, the pick's picture where it's stamped.</summary>
    private static List<string> Uqms(JsonElement turn)
    {
        var calls = new List<string>();
        foreach (int i in turn.Ints())
        {
            foreach (string call in i >= 0 ? new[] { Calls[i] } : Groups[-1 - i].Select(k => Calls[k]))
            {
                if (!call.StartsWith("[\"pick\"", StringComparison.Ordinal))
                {
                    calls.Add(call);
                    continue;
                }
                int[] at = JsonNode.Parse(call)!.AsArray().Skip(1).Select(v => v!.GetValue<int>()).ToArray();
                foreach (var c in Pick)
                    calls.Add(new JsonArray("s", c[1].GetString(), c[2].GetInt32(), at[0] + c[3].GetInt32(), at[1] + c[4].GetInt32(),
                        at[2], at[3], at[4], at[5]).ToJsonString());
            }
        }
        return calls;
    }

    // A ship's icons have 4 frames as the recorder has them, its melee icon 2.
    private static int FrameCount(string sheet) => Drawn.GetProperty("frames").TryGetProperty(sheet, out var count) ? count.GetInt32() : 4;

    private static URect FrameRect(string sheet, int frame)
    {
        var r = Drawn.GetProperty("rects").EnumerateArray().Single(x => x[0].GetString() == sheet && x[1].GetInt32() == frame);
        return new URect(-r[2].GetInt32(), -r[3].GetInt32(), r[4].GetInt32(), r[5].GetInt32());
    }

    // The ships with the recorder's names for their pictures.
    private static readonly ShipDescriptionsNamed Named = new();

    private sealed class ShipDescriptionsNamed
    {
        public readonly Dictionary<string, string> Sheets = new();
        public readonly Dictionary<string, int> Index = new();

        public ShipDescriptionsNamed()
        {
            foreach (var ship in MeleeShips.All)
            {
                var d = MeleeSetupScreenTests.Ships[ship.Id()];
                Sheets[d.Graphics.Icons!] = $"icons:{(int)ship}";
                Sheets[d.Graphics.MeleeIcon!] = $"melee:{(int)ship}";
                Index[d.Id] = (int)ship;
            }
        }
    }

    private static UqmDraw AsRecorded(UqmDraw d) => Named.Sheets.TryGetValue(d.Sheet, out string? sheet) ? d with { Sheet = sheet } : d;

    // MELEE_STRING_BASE + 4 to 8 are the prebuilt teams' names, not drawn.
    private MeleeSetupDrawing Open(MeleeSetup setup) => new(new UqmCanvas(FrameCount, FrameRect, Leading),
        new MeleeSetupScreen(setup, MeleeSetupScreenTests.Prebuilt, new TeamFiles(_dir), MeleeSetupScreenTests.Joystick,
            MeleeSetupDrawing.NameWidth(Font), 0),
        MeleeSetupScreenTests.Ships, StarbaseScreensTests.Placeholder, _ => Font, (d, i) => i == 1 ? $"{{ship {Named.Index[d.Id]}}}" : "?");

    private static List<string> Take(MeleeSetupDrawing view)
    {
        var calls = view.Drawn.Select(d => Words(AsRecorded(d))).ToList();
        view.Drawn.Clear();
        return calls;
    }

    private static void Same(IReadOnlyList<string> want, IReadOnlyList<string> got, string where)
    {
        for (int i = 0; i < Math.Max(want.Count, got.Count); ++i)
            Assert.True(i < want.Count && i < got.Count && want[i] == got[i],
                $"{where}, call {i} of {want.Count}:\n UQM  {(i < want.Count ? want[i] : "(none)")}\n port {(i < got.Count ? got[i] : "(none)")}");
    }

    // golden/meleemenu.c's n: events: PlayerControl's bits, a slot's ship, a team's name.
    private static MeleeEdit FromElsewhere(string ev)
    {
        var part = ev.Split(':');
        var side = (MeleePlace)int.Parse(part[2], System.Globalization.CultureInfo.InvariantCulture);
        return part[1] switch
        {
            "c" => new MeleeEdit.Control(side, part[3] == "24" ? MeleeControl.Guest : MeleeControl.Human),
            "s" => new MeleeEdit.Ship(side, int.Parse(part[3], System.Globalization.CultureInfo.InvariantCulture),
                (MeleeShip)int.Parse(part[4], System.Globalization.CultureInfo.InvariantCulture)),
            _ => new MeleeEdit.Name(side, Encoding.UTF8.GetString(Convert.FromHexString(part[3]))),
        };
    }

    public static IEnumerable<object[]> Cases() => Drawn.GetProperty("cases").EnumerateArray()
        .Concat(Drawn.GetProperty("more").EnumerateArray()).Select(c => new object[] { c.GetProperty("name").GetString()! });

    private static JsonElement Case(JsonElement cases, string name) =>
        cases.EnumerateArray().SingleOrDefault(c => c.GetProperty("name").GetString() == name);

    [Theory]
    [MemberData(nameof(Cases))]
    public void EachTurnDrawsWhatUqmsDoes(string name)
    {
        var run = Case(Menu.GetProperty("cases"), name);
        var draw = Case(Drawn.GetProperty("cases"), name);
        if (run.ValueKind == JsonValueKind.Undefined)
            run = draw = Case(Drawn.GetProperty("more"), name);
        foreach (var f in run.GetProperty("files").EnumerateObject())
            File.WriteAllBytes(Path.Combine(_dir, Encoding.UTF8.GetString(Convert.FromHexString(f.Name))), MeleeSetupScreenTests.Bytes(f.Value));
        var config = run.GetProperty("config");
        var view = Open(config.ValueKind == JsonValueKind.Null ? MeleeSetup.Default(MeleeSetupScreenTests.StandIns())
            : MeleeSetupScreenTests.FromConfig(MeleeSetupScreenTests.Bytes(config)));
        var screen = view.Screen;
        var steps = run.GetProperty("steps").EnumerateArray().ToArray();
        var draws = draw.GetProperty("draw").EnumerateArray().ToArray();
        Assert.Equal(steps.Length, draws.Length);
        Assert.Empty(view.Drawn);   // nothing before the first turn
        string? putBack = null;
        long t = 0;
        for (int i = 0; i < steps.Length; ++i)
        {
            t += steps[i][0].GetInt64();
            var events = steps[i][1].EnumerateArray().Select(e => e.GetString()!).ToArray();
            foreach (string ev in events.Where(e => e[0] == 'n'))
                Assert.True(screen.Apply(FromElsewhere(ev)), $"{name}, step {i}: {ev} changes nothing");
            Assert.Empty(view.Drawn);
            MeleeSetupScreenTests.Send(screen, events.Where(e => e[0] != 'n').ToArray());
            if (steps[i].GetArrayLength() > 2)
            {   // aborted: the screen goes, whatever UQM still draws on it
                screen.Close();
                Assert.Empty(view.Drawn);
                continue;
            }
            screen.Step(t);
            var want = Uqms(draws[i]);
            if (putBack is not null)
                want.Insert(0, putBack);
            putBack = null;
            if (screen.SavingShown && screen.State != MeleeSetupState.SaveProblem)
            {   // a save that went well: UQM's box is only up while it writes, the port's until the next turn
                int at = want.FindLastIndex(c => c.StartsWith("[\"restore\"", StringComparison.Ordinal));
                putBack = want[at];
                want.RemoveAt(at);
            }
            Same(want, Take(view), $"{name}, step {i} (at {t}, {steps[i][1].GetRawText()})");
            if (screen.State == MeleeSetupState.Battle)
                screen.BattleOver();
        }
        Assert.Equal(MeleeSetupState.Closed, screen.State);
    }

    // ------------------------------------------------------------ the port's own

    private static readonly MeleeTeam Two = MeleeTeam.Of("Two", (MeleeShip)3, (MeleeShip)4), One = MeleeTeam.Of("One", (MeleeShip)9);

    private static MeleeSetup Setup(MeleeTeam top, MeleeTeam bottom) =>
        new(new MeleeSide(MeleeControl.Human, top), new MeleeSide(MeleeControl.Human, bottom));

    private static long Press(MeleeSetupDrawing view, long now, params string[] keys)
    {
        foreach (string key in keys)
        {
            view.Screen.Step(now += Frame);
            if (key.Length > 0)
                MeleeSetupScreenTests.Send(view.Screen, "=" + key);
            view.Screen.Step(now += Frame);
        }
        return now;
    }

    // What changes from elsewhere draw: the control unlit, the ship's box over the top's third, its value and its name.
    private static bool Draws(IEnumerable<string> calls, params string[] starts) =>
        starts.All(s => calls.Any(c => c.StartsWith(s, StringComparison.Ordinal)));

    private const string GuestsIcon = "[\"s\",\"graphics.meleemenu\",33,", ShipSeven = "[\"s\",\"melee:7\",0,89,38,",
        Theirs = "[\"t\",\"micro\",2,103,0,-1,\"Theirs\",";

    private static void ChangeAll(MeleeSetupScreen screen)
    {
        Assert.True(screen.Apply(new MeleeEdit.Control(MeleePlace.Bottom, MeleeControl.Guest)));
        Assert.True(screen.Apply(new MeleeEdit.Ship(MeleePlace.Top, 2, (MeleeShip)7)));
        Assert.True(screen.Apply(new MeleeEdit.Name(MeleePlace.Top, "Theirs")));
    }

    [Theory]
    [InlineData("the pick", MeleeSetupState.Pick, "Down,Space", "Space", "Return")]
    [InlineData("the pick, a ship taken", MeleeSetupState.Pick, "Down,Return", "Space", "Return")]
    [InlineData("Load's list", MeleeSetupState.Load, "Down,Space", "Up", "Return")]
    [InlineData("a save problem", MeleeSetupState.SaveProblem, ",Down", "Up", "Up", "Return")]
    public void AChangeFromElsewhereWaitsForWhatIsOverTheFleets(string what, MeleeSetupState state, string then, params string[] keys)
    {
        var view = Open(Setup(Two.Named(state == MeleeSetupState.SaveProblem ? "a/b" : "Two"), One));
        long t = Press(view, 0, keys);
        Assert.Equal(state, view.Screen.State);
        Take(view);
        ChangeAll(view.Screen);
        Assert.Empty(view.Drawn);
        var over = new List<string>();
        foreach (string key in then.Split(','))
        {
            Assert.Equal(state, view.Screen.State);
            Assert.False(Draws(over, ShipSeven) || Draws(over, Theirs) || Draws(over, GuestsIcon), $"{what}: drawn under it");
            t = Press(view, t, key);
            over = Take(view);
        }
        Assert.NotEqual(state, view.Screen.State);
        view.Screen.Step(t += Frame);
        over.AddRange(Take(view));
        Assert.True(Draws(over, ShipSeven, Theirs, GuestsIcon), what);
        // Once drawn, not again.
        view.Screen.Step(t + Frame);
        Assert.False(Draws(Take(view), ShipSeven) || Draws(over, "[\"s\",\"graphics.meleemenu\",34,"), what);
    }

    [Fact]
    public void AChangeFromElsewhereOverABattleConfirmedIsDrawnAtTheNextTurn()
    {
        var view = Open(Setup(Two, One));
        long t = Press(view, 0, "Return");
        Assert.Equal(MeleeSetupState.Confirm, view.Screen.State);
        Take(view);
        ChangeAll(view.Screen);
        Assert.Empty(view.Drawn);
        view.Screen.Step(t += Frame);
        Assert.True(Draws(Take(view), ShipSeven, Theirs, GuestsIcon));
    }

    /// <summary>The status line under the fleets (DrawMeleeStatusMessage: stage 6d item 8): its place put back and drawn when it's another, in lines as wide as the fleets, and again once something was put back over it.</summary>
    [Fact]
    public void TheStatusLineIsDrawnWhenItChanges()
    {
        var view = Open(Setup(Two, One));
        long t = Press(view, 0, "");
        Take(view);
        view.Screen.Status = "Waiting for Ann to confirm.";
        view.Screen.Step(t += Frame);
        var calls = Take(view);
        Assert.Contains(calls, c => c.StartsWith("[\"t\",\"micro\",2,", StringComparison.Ordinal) && c.Contains("Waiting", StringComparison.Ordinal));
        view.Screen.Step(t += Frame);
        Assert.DoesNotContain(Take(view), c => c.Contains("Waiting", StringComparison.Ordinal));
        // One wider than the fleets goes on in another line, below; none, and it's gone.
        view.Screen.Status = string.Join(" ", Enumerable.Repeat("Waiting", 12));
        view.Screen.Step(t += Frame);
        Assert.InRange(Take(view).Count(c => c.Contains("Waiting", StringComparison.Ordinal)), 2, 3);
        view.Screen.Status = "";
        view.Screen.Step(t += Frame);
        calls = Take(view);
        Assert.NotEmpty(calls);
        Assert.DoesNotContain(calls, c => c.Contains("Waiting", StringComparison.Ordinal));
        // Drawn afresh with the screen, after a battle.
        view.Screen.Status = "Again.";
        view.Screen.Step(t += Frame);
        view.Screen.Begin();
        view.Screen.BattleOver();
        Take(view);
        view.Screen.Step(t += Frame);
        view.Screen.Step(t += Frame);
        Assert.Contains(Take(view), c => c.Contains("Again.", StringComparison.Ordinal));
    }

    [Fact]
    public void SavingIsUpUntilTheNextTurnAndABattlesReturnDrawsAfresh()
    {
        var view = Open(Setup(Two, One));
        long t = Press(view, 0, "Up", "Up");
        view.Screen.Step(t += Frame);
        Take(view);
        MeleeSetupScreenTests.Send(view.Screen, "=Return");
        view.Screen.Step(t += Frame);
        Assert.True(view.Screen.SavingShown);
        var up = Take(view);
        Assert.StartsWith("[\"save\"", up[0], StringComparison.Ordinal);
        Assert.True(Draws(up, "[\"t\",\"starcon\",160,123,1,-1,\"{gs:" + GameStrings.SavegameBase + "}\""));
        Assert.False(Draws(up, "[\"restore\""));
        view.Screen.Step(t += Frame);
        Assert.Equal(up[0].Replace("save", "restore", StringComparison.Ordinal), Take(view)[0]);
        // A battle: nothing while it's fought, the changes made meanwhile in the screen drawn afresh after it.
        t = Press(view, t, "Down", "Down", "Return", "");
        Assert.Equal(MeleeSetupState.Battle, view.Screen.State);
        Take(view);
        ChangeAll(view.Screen);
        view.Screen.Step(t += Frame);
        Assert.Empty(view.Drawn);
        view.Screen.BattleOver();
        view.Screen.Step(t += Frame);
        var afresh = Take(view);
        Assert.StartsWith("[\"c\",0,0,320,240,", afresh[0], StringComparison.Ordinal);
        Assert.True(Draws(afresh, ShipSeven, Theirs, GuestsIcon));
        view.Screen.Step(t + Frame);
        Assert.False(Draws(Take(view), ShipSeven));
    }

    // ------------------------------------------------------------ painted

    /// <summary>The screen with the content's pictures, fonts and strings, painted turn by turn on a raster it keeps.</summary>
    private sealed class Painted
    {
        private readonly Dictionary<string, SpriteSheet> _sheets = new();
        private readonly Func<string, SpriteSheet> _load;
        private readonly ColorMaps _maps = new();
        private readonly ScreenRaster _raster;
        private long _now;

        public readonly MeleeSetupDrawing View;

        public Painted(ContentPackage p, MeleeSetup? setup, TeamFiles files)
        {
            var animations = new AnimationSheets(p);
            _load = s => SpriteSheet.Load(animations, s);
            _maps.Set(BinaryTable.Load(p, "colortable.main")[0]);
            var strings = GameStrings.Load(p);
            var fonts = new[] { "starcon", "tiny", "micro" }.ToDictionary(f => f, f => UqmFont.Load(p, "font." + f));
            var screen = new MeleeSetupScreen(setup ?? MeleeSetup.Default(strings), PrebuiltTeams.All(strings), files, null,
                MeleeSetupDrawing.NameWidth(fonts["micro"]), 0);
            View = new MeleeSetupDrawing(new UqmCanvas(s => Sheet(s).Count, Rect, fonts.ToDictionary(f => f.Key, f => f.Value.Leading)), screen,
                MeleeSetupScreenTests.Ships, i => strings[i], f => fonts[f], (d, i) => StringTable.Load(p, d.RaceStrings!)[i]);
            _raster = new ScreenRaster((s, i) => Sheet(s).Render(i, _maps), f => fonts[f]);
        }

        private SpriteSheet Sheet(string s) => _sheets.TryGetValue(s, out var sheet) ? sheet : _sheets[s] = _load(s);

        public URect Rect(string s, int i)
        {
            var f = Sheet(s).Render(i, _maps);
            return new URect(-f.HotSpotX, -f.HotSpotY, f.Width, f.Height);
        }

        /// <summary>A turn for each key (none for ""), and one without after it; the screen then.</summary>
        public byte[] Press(params string[] keys)
        {
            foreach (string key in keys)
            {
                MeleeSetupScreenTests.Send(View.Screen, key.Length == 0 ? Array.Empty<string>() : new[] { key.Contains(':', StringComparison.Ordinal) ? key : "=" + key });
                View.Screen.Step(_now += Frame);
                View.Screen.Step(_now += Frame);
                _raster.Paint(View.Drawn);
                View.Drawn.Clear();
            }
            return _raster.Rgba.ToArray();
        }
    }

    /// <summary>
    /// Whatever goes over the fleets leaves them as they were: the pick, Load's
    /// list, "Saving . . ." and a save problem's box, the grid's lit boxes;
    /// and a change drawn alone looks as it does in the screen drawn afresh.
    /// Battle! and the panel, which flash and change, are left out.
    /// </summary>
    [ContentFact]
    public void ByChangesItLooksAsItDoesDrawnAfresh() => TestContent.With(p =>
    {
        void Alike(byte[] want, byte[] got, URect battle, string what)
        {
            int differ = 0;
            for (int i = 0; i < want.Length; ++i)
            {
                int x = i / 4 % ScreenRaster.Width, y = i / 4 / ScreenRaster.Width;
                bool out_ = x >= battle.X && x < battle.X + battle.W && y >= battle.Y && y < battle.Y + battle.H
                    || x >= 253 && x < 317 && y >= 76 && y < 141;
                if (want[i] != got[i] && !out_)
                    ++differ;
            }
            Assert.True(differ == 0, $"{what}: {differ} bytes differ");
        }
        var files = new TeamFiles(_dir);
        var it = new Painted(p, null, files);
        var battle = it.Rect(MeleeSetupDrawing.MenuSheet, 26);
        var opened = it.Press("");
        Assert.True(opened.Where((b, i) => i % 4 < 3 && b != 0).Count() > 100_000);   // a picture, not black
        var up = it.Press("Up", "Return");
        Assert.NotEqual(opened, up);
        Alike(opened, it.Press("Down", "PageDown", "PageDown", "Space", "Down", ""), battle, "after Load's list");
        it.Press("Space", "Right", "Right", "Return", "Down", "Up", "Space");
        Alike(opened, it.Press("Right", "Down", "Space", ""), battle, "after a pick left and the grid");
        it.Press("Up", "Up", "Return");
        Alike(opened, it.Press("Down", "Down", ""), battle, "after a save");
        // Changes: a ship picked, one taken away, a team loaded.
        it.Press("Space", "Return", "Down", "Return", "Delete", "Space");
        var changed = it.Press("Down", "Return", "Down", "Return", "Up", "");
        Assert.Equal(MeleeSetupState.Menu, it.View.Screen.State);
        Assert.Equal(MeleeOption.Battle, it.View.Screen.Option);
        Assert.NotEqual(MeleeSetup.Default(GameStrings.Load(p)), it.View.Screen.Setup);
        Alike(new Painted(p, it.View.Screen.Setup, files).Press(""), changed, battle, "after changes");
        // A team that can't be saved.
        var team = it.View.Screen.Setup.Top.Team.Named("a/b");
        it = new Painted(p, it.View.Screen.Setup with { Top = new MeleeSide(MeleeControl.Human, team) }, files);
        opened = it.Press("");
        it.Press("Up", "Up", "Return", "");
        Assert.Equal(MeleeSetupState.SaveProblem, it.View.Screen.State);
        it.Press("Down", "", "Down", "Down");
        Assert.Equal(MeleeOption.Battle, it.View.Screen.Option);
        Alike(opened, it.Press(""), battle, "after a save problem");
    });
}
