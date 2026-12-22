// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using System.Text.Json;
using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Melee;
using Crateris.Core.Session;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// Super Melee's setup screen (stage 6d item 3) against UQM's own Melee ()
/// driven by the same keys at the same times (tests/golden/melee-menu.json,
/// tools/extract/golden/meleemenu.c): after each turn of its loop, where the
/// cursor is, both teams, their values and controls, the ship picked, the
/// panel, Load's list, the name typed and the sounds; and the team files and
/// the setup left at the end. Then what the port has of its own: the changes
/// as messages, and the battle's place.
/// </summary>
[Trait("Topic", "melee")]
public sealed class MeleeSetupScreenTests : IDisposable
{
    internal static readonly JsonElement Recorded = Golden.Load("melee-menu");
    internal static readonly ShipDescriptions Ships = ShipDescriptions.Load(Path.Combine(AppContext.BaseDirectory, "data"));
    internal static readonly IReadOnlyList<MeleeTeam> Prebuilt = PrebuiltTeams.All(StandIns());
    internal static readonly JoystickAlphabet Joystick = JoystickAlphabet.Of(
        Recorded.GetProperty("joystick").EnumerateArray().Select(s => s.GetString()!).ToArray())!;

    private const int Frame = 28;   // a turn of the recording's

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "crateris-melee-menu-" + Guid.NewGuid().ToString("N"));

    public MeleeSetupScreenTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    // The game strings with the recorder's stand-ins for the first five prebuilt teams' names (the real ones are content).
    internal static GameStrings StandIns()
    {
        var names = Recorded.GetProperty("stand_ins").EnumerateArray().Select(n => Encoding.UTF8.GetString(Bytes(n))).ToArray();
        var text = new StringBuilder();
        for (int i = 0; i < GameStrings.Count; ++i)
            text.Append($"#(S{i})\n{(i - GameStrings.MeleeBase - 4 is >= 0 and < 5 and var n ? names[n] : $"string {i}")}\n");
        return new GameStrings(StringTable.Parse(Encoding.UTF8.GetBytes(text.ToString())));
    }

    internal static byte[] Bytes(JsonElement hex) => Convert.FromHexString(hex.GetString()!);

    private static string Hex(ReadOnlySpan<byte> bytes) => Convert.ToHexString(bytes).ToLowerInvariant();

    /// <summary>The recorder's font: every character 6 pixels wide, 'W' 12 and 'i' 5, the last's spacing not counted.</summary>
    internal static int Width(string text) => Math.Max(text.EnumerateRunes().Sum(r => r.Value switch { 'W' => 12, 'i' => 5, _ => 6 }) - 1, 0);

    private MeleeSetupScreen Open(MeleeSetup setup, long now = 0) => new(setup, Prebuilt, new TeamFiles(_dir), Joystick, Width, now);

    // ------------------------------------------------------------ as the recording has things

    // UQM's PlayerControl bytes (intel.h): the kind's bits and the rating's.
    private static readonly MeleeControl[] Controls = { MeleeControl.Human, MeleeControl.Standard, MeleeControl.Good, MeleeControl.Awesome };
    private static readonly int[] ControlBytes = { 0x11, 0x16, 0x26, 0x46 };

    private static int ByteOf(MeleeControl control) => ControlBytes[Array.IndexOf(Controls, control)];

    /// <summary>UQM's melee.cfg: the bottom's control, the top's team, the top's control, the bottom's team.</summary>
    internal static MeleeSetup FromConfig(ReadOnlySpan<byte> cfg)
    {
        var bottom = Controls[Array.IndexOf(ControlBytes, cfg[0])];
        var top = Controls[Array.IndexOf(ControlBytes, cfg[1 + MeleeTeam.FileSize])];
        return new MeleeSetup(new MeleeSide(top, MeleeTeam.Read(cfg.Slice(1, MeleeTeam.FileSize))!),
            new MeleeSide(bottom, MeleeTeam.Read(cfg.Slice(2 + MeleeTeam.FileSize, MeleeTeam.FileSize))!));
    }

    private static byte[] ToConfig(MeleeSetup s) =>
        new[] { (byte)ByteOf(s.Bottom.Control) }.Concat(s.Top.Team.ToFile()).Append((byte)ByteOf(s.Top.Control)).Concat(s.Bottom.Team.ToFile()).ToArray();

    private static string Words(MeleeTeam team) =>
        $"[\"{Hex(team.NameBytes)}\",[{string.Join(",", team.Ships.Select(s => (int)s))}],{team.Value(Ships)}]";

    /// <summary>The screen's state, each of the recording's fields as its JSON has it.</summary>
    private static Dictionary<string, string> Words(MeleeSetupScreen s) => new()
    {
        ["state"] = s.State switch
        {
            MeleeSetupState.Grid => "\"edit\"",
            MeleeSetupState.SaveProblem => "\"problem\"",
            var state => $"\"{state.ToString().ToLowerInvariant()}\"",
        },
        ["option"] = $"{s.State switch { MeleeSetupState.Grid or MeleeSetupState.Name => 8, MeleeSetupState.Pick => 9, _ => (int)s.Option }}",
        ["at"] = $"[{(int)s.Side},{s.Row},{s.Column}]",
        ["ship"] = $"{(int)(s.State switch
        {
            MeleeSetupState.Pick => s.PickShip,
            MeleeSetupState.Grid when s.Slot is int slot => s.Setup[s.Side].Team[slot],
            _ => MeleeShip.None,
        })}",
        ["panel"] = s.Panel.Kind switch
        {
            MeleePanelKind.Blank => "null",
            MeleePanelKind.EmptySlot => "\"slot\"",
            MeleePanelKind.TeamName => "\"name\"",
            _ => $"{(int)s.Panel.Ship}",
        },
        ["load"] = $"[{s.LoadTop},{s.LoadCursor}]",
        ["setup"] = $"[{ByteOf(s.Setup.Bottom.Control)},{ByteOf(s.Setup.Top.Control)},{Words(s.Setup.Top.Team)},{Words(s.Setup.Bottom.Team)}]",
        ["entry"] = s.NameEntry is { } e ? $"[\"{Hex(Encoding.UTF8.GetBytes(e.Text))}\",{e.Cursor},{(e.JoystickMode ? "true" : "false")}]" : "null",
        ["sounds"] = $"[{string.Join(",", s.Sounds.Select(x => $"\"{x.ToString().ToLowerInvariant()}\""))}]",
    };

    internal static void Send(MeleeSetupScreen screen, params string[] events)
    {
        foreach (string ev in events)
        {
            if (ev.StartsWith("t:", StringComparison.Ordinal))
            {
                screen.Input.Type(ev[2..]);
                continue;
            }
            var keys = MenuKeyBindings.Of(ev[1..]);
            if (ev[0] is '+' or '=')
                screen.Input.KeyDown(keys);
            if (ev[0] is '-' or '=')
                screen.Input.KeyUp(keys);
        }
    }

    public static IEnumerable<object[]> Cases() => Recorded.GetProperty("cases").EnumerateArray().Select(c => new object[] { c.GetProperty("name").GetString()! });

    [Theory]
    [MemberData(nameof(Cases))]
    public void EachKeyDoesWhatUqmsDoes(string name)
    {
        var c = Recorded.GetProperty("cases").EnumerateArray().Single(x => x.GetProperty("name").GetString() == name);
        var files = c.GetProperty("files").EnumerateObject().ToDictionary(f => Encoding.UTF8.GetString(Convert.FromHexString(f.Name)), f => f.Value.GetString()!);
        foreach (var (file, data) in files)
            File.WriteAllBytes(Path.Combine(_dir, file), Convert.FromHexString(data));
        var config = c.GetProperty("config");
        var screen = Open(config.ValueKind == JsonValueKind.Null ? MeleeSetup.Default(StandIns()) : FromConfig(Bytes(config)));
        var want = c.GetProperty("opened").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetRawText());
        Assert.Equal(want["setup"], Words(screen)["setup"]);
        var steps = c.GetProperty("steps").EnumerateArray().ToArray();
        var after = c.GetProperty("after").EnumerateArray().ToArray();
        Assert.Equal(steps.Length, after.Length);
        var setup = screen.Setup;
        long t = 0;
        for (int i = 0; i < steps.Length; ++i)
        {
            t += steps[i][0].GetInt64();
            Send(screen, steps[i][1].EnumerateArray().Select(e => e.GetString()!).ToArray());
            if (steps[i].GetArrayLength() > 2)
                screen.Close();
            else
                screen.Step(t);
            var events = new List<string>();
            if (screen.SavingShown)
                events.Add("\"saving\"");
            if (screen.State == MeleeSetupState.Battle)
            {   // fought and over at once
                events.Add("\"battle\"");
                screen.BattleOver();
            }
            want["sounds"] = want["events"] = "[]";
            foreach (var p in after[i].EnumerateObject())
                want[p.Name] = p.Value.GetRawText();
            var got = Words(screen);
            got["events"] = $"[{string.Join(",", events)}]";
            if (screen.State == MeleeSetupState.Closed)
            {   // UQM leaves its MeleeOption and currentShip as they were in the grid
                want.Remove("option");
                want.Remove("ship");
            }
            foreach (var (field, value) in want)
                Assert.True(value == got[field], $"{name}, step {i} (at {t}, {steps[i][1].GetRawText()}): {field} is {got[field]}, UQM's {value}");
            // The turn's changes are the setup's, all of them.
            setup = screen.Edits.Aggregate(setup, (s, edit) => edit.Of(s));
            Assert.Equal(setup, screen.Setup);
        }
        Assert.Equal(MeleeSetupState.Closed, screen.State);
        Assert.Equal(c.GetProperty("config_after").GetString(), Hex(ToConfig(screen.Setup)));
        foreach (var f in c.GetProperty("files_after").EnumerateObject())
            files[Encoding.UTF8.GetString(Convert.FromHexString(f.Name))] = f.Value.GetString()!;
        Assert.Equal(files.OrderBy(f => f.Key, StringComparer.Ordinal),
            Directory.GetFiles(_dir).ToDictionary(f => Path.GetFileName(f), f => Hex(File.ReadAllBytes(f))).OrderBy(f => f.Key, StringComparer.Ordinal));
    }

    // ------------------------------------------------------------ the port's own

    private static readonly MeleeTeam Two = MeleeTeam.Of("Two", (MeleeShip)3, (MeleeShip)4), One = MeleeTeam.Of("One", (MeleeShip)9);

    private static MeleeSetup Setup(MeleeTeam top, MeleeTeam bottom, MeleeControl atTop = MeleeControl.Human, MeleeControl atBottom = MeleeControl.Human) =>
        new(new MeleeSide(atTop, top), new MeleeSide(atBottom, bottom));

    /// <summary>A turn for each key (none for ""), and one without between them.</summary>
    private static long Press(MeleeSetupScreen screen, long now, params string[] keys)
    {
        foreach (string key in keys)
        {
            screen.Step(now += Frame);
            if (key.Length > 0)
                Send(screen, "=" + key);
            screen.Step(now += Frame);
        }
        return now;
    }

    [Fact]
    public void EachChangeIsAMessageMadeInItsTurn()
    {
        var screen = Open(Setup(Two, One));
        long t = Press(screen, 0, "Space");
        Assert.Empty(screen.Edits);
        t = Press(screen, t, "Delete");
        Assert.Equal(new MeleeEdit[] { new MeleeEdit.Ship(MeleePlace.Top, 0, MeleeShip.None) }, screen.Edits);
        screen.Step(t += Frame);
        Assert.Empty(screen.Edits);
        t = Press(screen, t, "Return", "Right", "Return");   // slot 2: ship 4 on to 0
        Assert.Equal(new MeleeEdit[] { new MeleeEdit.Ship(MeleePlace.Top, 1, (MeleeShip)0) }, screen.Edits);
        t = Press(screen, t, "Down", "Down", "Return");
        Send(screen, "t:Num ", "=Return");
        screen.Step(t += Frame);
        Assert.Equal(new MeleeEdit[] { new MeleeEdit.Name(MeleePlace.Top, "Num Two") }, screen.Edits);
        t = Press(screen, t, "Space", "Down", "Return", "Return");
        Assert.Equal(new MeleeEdit[] { new MeleeEdit.Team(MeleePlace.Bottom, Prebuilt[0]) }, screen.Edits);
        t = Press(screen, t, "Down", "Down", "Return");
        Assert.Equal(new MeleeEdit[] { new MeleeEdit.Control(MeleePlace.Bottom, MeleeControl.Standard) }, screen.Edits);
        Assert.Equal(Setup(Two.With(0, MeleeShip.None).With(1, (MeleeShip)0).Named("Num Two"), Prebuilt[0], atBottom: MeleeControl.Standard), screen.Setup);
        // What changes nothing is no message: the team loaded again, an empty slot emptied, a ship picked again.
        t = Press(screen, t, "Up", "Up", "Return", "Return");
        Assert.Equal(MeleeSetupState.Menu, screen.State);
        Assert.Empty(screen.Edits);
        t = Press(screen, t, "Space", "Delete");
        Assert.Equal(1, screen.Column);
        Assert.Empty(screen.Edits);
        Press(screen, t, "Return", "Return");
        Assert.Equal(2, screen.Column);
        Assert.Empty(screen.Edits);
    }

    [Fact]
    public void AChangeFromElsewhereShowsWhereItShows()
    {
        var screen = Open(Setup(Two, One));
        long t = Press(screen, 0, "");
        // In the menu the panel shows nothing of it.
        Assert.True(screen.Apply(new MeleeEdit.Ship(MeleePlace.Top, 0, (MeleeShip)7)));
        Assert.Equal(MeleePanel.Blank, screen.Panel);
        Assert.False(screen.Apply(new MeleeEdit.Ship(MeleePlace.Top, 0, (MeleeShip)7)));
        Assert.Empty(screen.Edits);   // only what's done here
        t = Press(screen, t, "Space");
        Assert.Equal(MeleePanel.Of((MeleeShip)7), screen.Panel);
        // In the grid the panel follows its slot, and only it.
        Assert.True(screen.Apply(new MeleeEdit.Ship(MeleePlace.Top, 0, (MeleeShip)8)));
        Assert.Equal(MeleePanel.Of((MeleeShip)8), screen.Panel);
        Assert.True(screen.Apply(new MeleeEdit.Ship(MeleePlace.Top, 1, (MeleeShip)1)));
        Assert.True(screen.Apply(new MeleeEdit.Ship(MeleePlace.Bottom, 0, (MeleeShip)2)));
        Assert.Equal(MeleePanel.Of((MeleeShip)8), screen.Panel);
        Assert.True(screen.Apply(new MeleeEdit.Team(MeleePlace.Top, MeleeTeam.Empty)));
        Assert.Equal(new MeleePanel(MeleePanelKind.EmptySlot, MeleeShip.None), screen.Panel);
        // In the pick it shows the ship picked, which goes over the change.
        t = Press(screen, t, "Return", "Down");
        Assert.True(screen.Apply(new MeleeEdit.Ship(MeleePlace.Top, 0, (MeleeShip)12)));
        Assert.Equal(MeleePanel.Of((MeleeShip)5), screen.Panel);
        t = Press(screen, t, "Return");
        Assert.Equal((MeleeShip)5, screen.Setup.Top.Team[0]);
        // The name changed under the one typed: what's typed goes over it.
        t = Press(screen, t, "Down", "Down", "Return");
        Assert.True(screen.Apply(new MeleeEdit.Name(MeleePlace.Top, "Theirs")));
        Send(screen, "t:Mine");
        screen.Step(t += Frame);
        Assert.Equal("Mine", screen.NameEntry!.Text);
        Press(screen, t, "Return");
        Assert.Equal("Mine", screen.Setup.Top.Team.Name);
        Assert.True(screen.Apply(new MeleeEdit.Control(MeleePlace.Bottom, MeleeControl.Guest)));
        Assert.Equal(MeleeControl.Guest, screen.Setup.Bottom.Control);
    }

    [Fact]
    public void AChangeFromElsewhereTakesBackABattleBeingConfirmed()
    {
        var screen = Open(Setup(Two, One));
        long t = Press(screen, 0, "Return");
        Assert.Equal(MeleeSetupState.Confirm, screen.State);
        // Nothing changed: still confirmed.
        Assert.False(screen.Apply(new MeleeEdit.Control(MeleePlace.Top, screen.Setup.Top.Control)));
        Assert.Equal(MeleeSetupState.Confirm, screen.State);
        // A change: back in the menu, on Battle!, and no battle by itself.
        Assert.True(screen.Apply(new MeleeEdit.Name(MeleePlace.Top, "Theirs")));
        Assert.Equal((MeleeSetupState.Menu, MeleeOption.Battle), (screen.State, screen.Option));
        for (int i = 0; i < 10; ++i)
            screen.Step(t += Frame);
        Assert.Equal(MeleeSetupState.Menu, screen.State);
        // A fleet emptied: Battle! is refused when it's taken again.
        t = Press(screen, t, "Return");
        Assert.Equal(MeleeSetupState.Confirm, screen.State);
        Assert.True(screen.Apply(new MeleeEdit.Team(MeleePlace.Bottom, MeleeTeam.Empty)));
        t = Press(screen, t, "", "Return");
        Assert.Equal(MeleeSetupState.Menu, screen.State);
        // Filled again, it starts.
        Assert.True(screen.Apply(new MeleeEdit.Team(MeleePlace.Bottom, One)));
        Press(screen, t, "Return", "");
        Assert.Equal(MeleeSetupState.Battle, screen.State);
    }

    [Fact]
    public void TheBattleWaitsForItsEnd()
    {
        var screen = Open(Setup(Two, One));
        long t = Press(screen, 0, "Return", "");
        Assert.Equal(MeleeSetupState.Battle, screen.State);
        Assert.Equal(Setup(Two, One), screen.Setup);
        // Its keys do nothing here, then or after it.
        Send(screen, "+Down", "=Space", "t:x");
        screen.Step(t += 100 * Frame);
        Assert.Equal(MeleeSetupState.Battle, screen.State);
        Assert.Empty(screen.Sounds);
        screen.BattleOver();
        Assert.Equal(MeleeSetupState.Menu, screen.State);
        for (int i = 0; i < 40; ++i)
        {
            screen.Step(t += Frame);
            Assert.Empty(screen.Sounds);
        }
        Assert.Equal((MeleeSetupState.Menu, MeleeOption.Battle), (screen.State, screen.Option));
        screen.BattleOver();   // nothing to end
        Press(screen, t, "Up");
        Assert.Equal(MeleeOption.LoadTop, screen.Option);
    }

    [Fact]
    public void ClosedItStaysClosed()
    {
        var screen = Open(Setup(Two, One));
        long t = Press(screen, 0, "Return", "");
        screen.Close();   // F10 in the battle
        Assert.Equal(MeleeSetupState.Closed, screen.State);
        screen.BattleOver();
        Press(screen, t, "Down", "Return");
        screen.Close();
        Assert.Equal(MeleeSetupState.Closed, screen.State);
        Assert.Empty(screen.Sounds);
        Assert.Equal(Setup(Two, One), screen.Setup);
    }

    [Fact]
    public void AGuestsSideGoesToAPlayerAndIsNoComputer()
    {
        var screen = Open(Setup(Two, One, MeleeControl.Guest, MeleeControl.Awesome));
        long t = Press(screen, 0, "");
        screen.Step(t += 2 * MeleeSetupScreen.AttractDelay);
        Assert.Equal(MeleeSetupState.Menu, screen.State);
        Press(screen, t, "Up", "Up", "Up", "Return");
        Assert.Equal(MeleeControl.Human, screen.Setup.Top.Control);
    }

    [Fact]
    public void ATeamThatCantBeSavedSaysWhy()
    {
        var screen = Open(Setup(Two.Named("a/b"), One));
        File.WriteAllText(Path.Combine(_dir, "bad.mle"), "short");
        long t = Press(screen, 0, "Up", "Up", "Return");
        Assert.Equal(MeleeSetupState.SaveProblem, screen.State);
        Assert.Contains("a/b", Assert.Single(screen.Problems), StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(_dir, "a")));
        Press(screen, t, "", "Down");
        Assert.Equal(MeleeSetupState.Menu, screen.State);
        // The list read again, and what's wrong with it.
        Assert.Contains("bad.mle", Assert.Single(screen.Problems), StringComparison.Ordinal);
        Assert.Equal(PrebuiltTeams.Count, screen.LoadTeams.Count);
        // With no folder at all, every save fails so.
        var none = new MeleeSetupScreen(Setup(Two, One), Prebuilt, null, null, null, 0);
        t = Press(none, 0, "Up", "Up", "Return");
        Assert.Equal(MeleeSetupState.SaveProblem, none.State);
        Press(none, t, "", "Down");
        Assert.Equal((MeleeSetupState.Menu, 0), (none.State, none.LoadCursor));
        Assert.Throws<ArgumentException>(() => new MeleeSetupScreen(Setup(Two, One), Array.Empty<MeleeTeam>(), null, null, null, 0));
    }

    [Fact]
    public void ANameThatIsntUtf8IsKeptUnlessItsChanged()
    {
        var file = One.ToFile();
        new byte[] { (byte)'A', (byte)'b', 0xFF, (byte)'c', 0 }.CopyTo(file, MeleeTeam.Slots);
        var team = MeleeTeam.Read(file)!;
        var screen = Open(Setup(team, One));
        long t = Press(screen, 0, "Space", "Down", "Down", "Return");
        Assert.Equal(("Ab", 0), (screen.NameEntry!.Text, screen.NameEntry.Cursor));
        t = Press(screen, t, "Return");
        Assert.Equal(team, screen.Setup.Top.Team);
        Assert.Empty(screen.Edits);
        t = Press(screen, t, "Return", "Delete", "Return");
        Assert.Equal("b", screen.Setup.Top.Team.Name);
        Assert.Equal(1, screen.Setup.Top.Team.NameBytes.Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextEntry("ab", 31, null, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextEntry("ab", 31, null, -1));
    }
}
