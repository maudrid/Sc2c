// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The in-game Settings (stage 6a item 8): UQM's SettingsMenu and DoSettings
/// over the entries shown (Sound, Music, Change Captain, Change Ship, Exit;
/// no Cyborg), Sound and Music turned off and on (their effect in
/// SoundOptionsTests), NameCaptainOrShip's naming through
/// <see cref="PlayerSession"/> (the buffer empty, the box's width, Enter
/// sending one rename, Esc none), the host taking a rename wherever the game
/// menu opens, and a guest's rename reaching the other clients in the snapshot.
/// </summary>
[Trait("Topic", "world")]
public class SettingsMenuTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly SystemCatalog Systems = SystemCatalog.Load(DataDir);
    private const int Sol = 82, Earth = 2, Luna = 1;

    // ------------------------------------------------------------ the menu's model

    [Fact]
    public void TheEntriesShownAreUqmsButCyborgTheCursorOnSoundRoundBothWays()
    {
        Assert.Equal(new[] { SettingsItem.Sound, SettingsItem.Music, SettingsItem.ChangeCaptain, SettingsItem.ChangeShip, SettingsItem.Exit },
            SettingsMenu.Shown);
        var menu = new SettingsMenu();
        Assert.Equal(SettingsItem.Sound, menu.Selected);   // SettingsMenu's SOUND_ON_SETTING
        Assert.False(menu.SaysEnterName);
        Assert.Equal(SettingsOutcome.Moved, menu.Press(MenuKey.Up));
        Assert.Equal(SettingsItem.Exit, menu.Selected);
        Assert.False(menu.SaysEnterName);   // FeedbackSetting has nothing for Exit
        Assert.Equal(SettingsOutcome.Moved, menu.Press(MenuKey.Down));
        Assert.Equal(SettingsItem.Sound, menu.Selected);
        Assert.Equal(SettingsOutcome.Moved, menu.Press(MenuKey.Down));
        Assert.Equal(SettingsItem.Music, menu.Selected);
        Assert.False(menu.SaysEnterName);
        Assert.Equal(SettingsOutcome.Moved, menu.Press(MenuKey.Down));
        Assert.Equal(SettingsItem.ChangeCaptain, menu.Selected);
        Assert.True(menu.SaysEnterName);
        Assert.Equal(SettingsOutcome.Moved, menu.Press(MenuKey.Right));
        Assert.Equal(SettingsItem.ChangeShip, menu.Selected);
        Assert.True(menu.SaysEnterName);
        menu.Press(MenuKey.Left);
        Assert.Equal(SettingsItem.ChangeCaptain, menu.Selected);
        for (int i = 0; i < 3; ++i)
            menu.Press(MenuKey.Left);
        Assert.Equal(SettingsItem.Exit, menu.Selected);
        // DoMenuChooser has no page keys.
        Assert.Equal(SettingsOutcome.None, menu.Press(MenuKey.PageUp));
        Assert.Equal(SettingsOutcome.None, menu.Press(MenuKey.PageDown));
        Assert.Equal(SettingsItem.Exit, menu.Selected);
    }

    [Fact]
    public void SelectTurnsSoundAndMusicNamesTheCaptainOrTheShipExitAndCancelGoBack()
    {
        SettingsOutcome Chosen(SettingsItem item)
        {
            var menu = new SettingsMenu();
            while (menu.Selected != item)
                menu.Press(MenuKey.Down);
            return menu.Press(MenuKey.Select);
        }
        Assert.Equal(SettingsOutcome.ToggleSound, Chosen(SettingsItem.Sound));
        Assert.Equal(SettingsOutcome.ToggleMusic, Chosen(SettingsItem.Music));
        Assert.Equal(SettingsOutcome.NameCaptain, Chosen(SettingsItem.ChangeCaptain));
        Assert.Equal(SettingsOutcome.NameShip, Chosen(SettingsItem.ChangeShip));
        Assert.Equal(SettingsOutcome.Closed, Chosen(SettingsItem.Exit));
        foreach (var item in SettingsMenu.Shown)
        {
            var menu = new SettingsMenu();
            while (menu.Selected != item)
                menu.Press(MenuKey.Down);
            Assert.Equal(SettingsOutcome.Closed, menu.Press(MenuKey.Cancel));
        }
    }

    // ------------------------------------------------------------ through the session

    private static ShipSnapshot Ship(string id, bool host, Activity activity = Activity.Hyperspace) =>
        new(id, id, host, host ? ShipKind.Flagship : ShipKind.Escort, 0, 0, 5000, 5000, 0, 0, 0, 100, 100, false, false, activity);

    private static long _frame;

    private static PlayerSession At(ShipSnapshot ship, InputScript? script = null)
    {
        var s = new PlayerSession(Systems, null, ship.Id, 32, script);
        s.Observe(new WorldSnapshot(++_frame, 2155, 2, 17, new[] { ship }));
        return s;
    }

    private static void Observe(PlayerSession s, ShipSnapshot ship, bool hostPaused = false) =>
        s.Observe(new WorldSnapshot(++_frame, 2155, 2, 17, new[] { ship }) { HostPaused = hostPaused });

    private static void Press(PlayerSession s, params MenuKey[] keys)
    {
        foreach (var k in keys)
            s.PressMenu(k);
    }

    // The hyperspace menu, its Game menu, then Settings (the game menu's fourth entry).
    private static PlayerSession InSettings(bool host = false)
    {
        var me = At(Ship(host ? "h" : "g", host));
        Press(me, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select);   // the game menu, on Save
        Press(me, MenuKey.Down, MenuKey.Down, MenuKey.Down, MenuKey.Select);     // Settings
        Assert.Equal(SettingsItem.Sound, me.Settings!.Selected);
        Press(me, MenuKey.Down, MenuKey.Down);   // Change Captain
        return me;
    }

    private static void Type(PlayerSession me, string text)
    {
        foreach (var ch in text.EnumerateRunes())
            me.PressName(null, ch.ToString());
    }

    [Fact]
    public void SoundAndMusicTurnOffAndOnSayingWhichTheCursorStaying()
    {
        var me = InSettings();
        var log = new List<string>();
        me.Logged += log.Add;
        Press(me, MenuKey.Up, MenuKey.Up);
        Assert.Contains("Settings: > Sound <  Music  Change Captain  Change Ship  Exit", me.StatusLines());
        Assert.Contains("Sound ON", me.StatusLines());
        me.PressMenu(MenuKey.Select);
        Assert.Equal((false, true, SettingsItem.Sound), (me.SoundOn, me.MusicOn, me.Settings!.Selected));
        Assert.Contains("Sound OFF", me.StatusLines());
        me.PressMenu(MenuKey.Select, repeat: true);   // held: nothing more
        Assert.False(me.SoundOn);
        me.PressMenu(MenuKey.Down);
        Assert.Contains("Music ON", me.StatusLines());
        me.PressMenu(MenuKey.Select);
        Assert.Equal((false, false, SettingsItem.Music), (me.SoundOn, me.MusicOn, me.Settings.Selected));
        Assert.Contains("Music OFF", me.StatusLines());
        // Kept by a load in the session, and by the Settings opened again.
        var fresh = me.ForLoadedGame(2);
        Assert.Equal((false, false), (fresh.SoundOn, fresh.MusicOn));
        me.PressMenu(MenuKey.Select);
        Press(me, MenuKey.Up, MenuKey.Select);
        Assert.Equal((true, true), (me.SoundOn, me.MusicOn));
        Assert.Equal(new[] { "Settings: Sound OFF", "Settings: Music OFF", "Settings: Music ON", "Settings: Sound ON" },
            log.Where(l => l.StartsWith("Settings: ")));
        Press(me, MenuKey.Up);
        Assert.Null(me.SettingsFeedback);   // Exit: none
    }

    [Fact]
    public void TheGameMenusSettingsSayEnterNameOnChangeCaptainTheShipWaiting()
    {
        var me = InSettings();
        Assert.Equal(SettingsItem.ChangeCaptain, me.Settings!.Selected);
        Assert.Equal(GameMenuItem.Settings, me.GameMenu!.Selected);
        var lines = me.StatusLines();
        Assert.Contains("Settings: Sound  Music  > Change Captain <  Change Ship  Exit", lines);
        Assert.Contains("Enter name", lines);
        Assert.DoesNotContain(lines, l => l.StartsWith("The game menu:"));
        Assert.Equal(ShipInput.None, me.NextInput(ShipInput.Thrust));
        Assert.True(me.HoldsWorld);
        Press(me, MenuKey.Up, MenuKey.Up, MenuKey.Up);
        Assert.Equal(SettingsItem.Exit, me.Settings.Selected);
        Assert.DoesNotContain("Enter name", me.StatusLines());
        // Exit back to the game menu, its cursor on Settings; Cancel there closes it.
        me.PressMenu(MenuKey.Select);
        Assert.Null(me.Settings);
        Assert.Equal(GameMenuItem.Settings, me.GameMenu.Selected);
        Assert.Contains("The game menu: Save  Load  Quit  > Settings <  Exit", me.StatusLines());
        me.PressMenu(MenuKey.Cancel);
        Assert.Null(me.GameMenu);
        Assert.NotNull(me.FlightMenu);
    }

    [Fact]
    public void ChangeCaptainTypesFromAnEmptyBufferAndEnterSendsOneRenameBackInTheSettings()
    {
        var me = InSettings();
        var log = new List<string>();
        me.Logged += log.Add;
        me.PressMenu(MenuKey.Select);
        Assert.NotNull(me.NameEntry);
        Assert.True(me.NamingCaptain);
        Assert.Equal("", me.NameEntry!.Text);   // NameCaptainOrShip's buffer starts empty
        Assert.Contains("Settings: the captain's name: |", me.StatusLines());
        Assert.Contains("Enter name", me.StatusLines());
        Type(me, "Hayes");
        me.PressName(TextKey.Left, null);
        Assert.Contains("Settings: the captain's name: Haye|s", me.StatusLines());
        Assert.Equal(ShipInput.None, me.NextInput(ShipInput.Thrust));
        Assert.Empty(me.TakeRenames());
        Assert.Equal(TextEntryStep.Done, me.PressName(TextKey.Select, null) & TextEntryStep.Done);
        Assert.Null(me.NameEntry);
        Assert.Equal(new[] { (true, "Hayes") }, me.TakeRenames());
        Assert.Empty(me.TakeRenames());   // once
        Assert.Contains("The captain renamed \"Hayes\"", log);
        // Back in the Settings, the cursor where it was; the flagship's name next.
        Assert.Equal(SettingsItem.ChangeCaptain, me.Settings!.Selected);
        Press(me, MenuKey.Down, MenuKey.Select);
        Assert.False(me.NamingCaptain);
        Assert.Contains("Settings: the flagship's name: |", me.StatusLines());
        Type(me, "Rocinante");
        me.PressName(TextKey.Select, null);
        Assert.Equal(new[] { (false, "Rocinante") }, me.TakeRenames());
        Assert.Equal(SettingsItem.ChangeShip, me.Settings!.Selected);
        // A key with no name typed does nothing.
        Assert.Equal(TextEntryStep.None, me.PressName(TextKey.Select, null));
        Assert.Empty(me.TakeRenames());
    }

    [Fact]
    public void EscLeavesTheOldNameAnEmptyNameIsANameAsUqmsAndHeldKeysDoNothing()
    {
        var me = InSettings();
        me.PressMenu(MenuKey.Select);
        Type(me, "Nobody");
        me.PressName(TextKey.Cancel, null);
        Assert.Null(me.NameEntry);
        Assert.Empty(me.TakeRenames());
        Assert.NotNull(me.Settings);
        // DoTextEntry's Enter keeps whatever is typed, nothing too.
        me.PressMenu(MenuKey.Select);
        me.PressName(TextKey.Select, null);
        Assert.Equal(new[] { (true, "") }, me.TakeRenames());
        // A held Select's repeats neither leave nor name.
        me.PressMenu(MenuKey.Select, repeat: true);
        Assert.Null(me.NameEntry);
        me.PressMenu(MenuKey.Up);
        me.PressMenu(MenuKey.Select, repeat: true);
        Assert.True(me.MusicOn);
        me.PressMenu(MenuKey.Cancel, repeat: true);
        Assert.NotNull(me.Settings);
        // The menu keys reach the name typed as its own (a script's): Select keeps it, Cancel leaves it.
        me.PressMenu(MenuKey.Down);
        me.PressMenu(MenuKey.Select);
        Type(me, "Kat");
        me.PressMenu(MenuKey.Left);
        Type(me, "e");
        me.PressMenu(MenuKey.Select);
        Assert.Equal(new[] { (true, "Kaet") }, me.TakeRenames());
        me.PressMenu(MenuKey.Select);
        me.PressMenu(MenuKey.Cancel);
        Assert.Null(me.NameEntry);
        Assert.Empty(me.TakeRenames());
    }

    [Fact]
    public void ACharacterThatMakesTheNameTooWideForItsBoxIsRefusedAndTheBytesCapIt()
    {
        var me = InSettings();
        var asked = new List<(bool, string)>();
        me.NameFits = (captain, text) =>
        {
            asked.Add((captain, text));
            return text.Length <= (captain ? 4 : 6);
        };
        me.PressMenu(MenuKey.Select);
        Type(me, "abcd");
        Assert.Equal(TextEntryStep.Refused, me.PressName(null, "e"));
        Assert.Equal("abcd", me.NameEntry!.Text);
        Assert.Contains((true, "abcde"), asked);
        // Each character in turn: a narrower box refuses those past it, the rest still typed in place.
        me.PressName(TextKey.Home, null);
        Assert.Equal(TextEntryStep.Refused, me.PressName(null, "x"));
        me.PressName(TextKey.Delete, null);
        Assert.Equal(TextEntryStep.Changed, me.PressName(null, "x"));
        Assert.Equal("xbcd", me.NameEntry.Text);
        me.PressName(TextKey.Select, null);
        Assert.Equal(new[] { (true, "xbcd") }, me.TakeRenames());
        // The flagship's box is its own.
        Press(me, MenuKey.Down, MenuKey.Select);
        Type(me, "abcdefgh");
        Assert.Equal("abcdef", me.NameEntry!.Text);
        Assert.Contains((false, "abcdefg"), asked);
        me.PressName(TextKey.Cancel, null);
        // With no box to measure, the bytes alone: SIS_NAME_SIZE less its NUL, 15.
        me.NameFits = null;
        me.PressMenu(MenuKey.Select);
        Type(me, "0123456789abcdefgh");
        Assert.Equal("0123456789abcde", me.NameEntry!.Text);
        Assert.Equal(TextEntryStep.Refused, me.PressName(null, "z") & TextEntryStep.Refused);
    }

    [Fact]
    public void TheSettingsAndTheNameCloseWithTheGameMenuWhenWhatItWasOpenedFromGoes()
    {
        var me = InSettings(host: true);
        me.PressMenu(MenuKey.Select);
        Type(me, "Lost");
        // A meeting takes the ship out of flight: the hyperspace menu, the game menu, the Settings and the name go.
        Observe(me, Ship("h", true, Activity.Talk));
        Assert.Null(me.GameMenu);
        Assert.Null(me.Settings);
        Assert.Null(me.NameEntry);
        Assert.Empty(me.TakeRenames());
        Assert.False(me.HoldsWorld);
        Assert.Equal(TextEntryStep.None, me.PressName(TextKey.Select, null));
        Assert.Empty(me.TakeRenames());
        // From orbit, the ship leaving orbit.
        var orbit = At(Ship("h", true, Activity.Orbit) with { SystemStar = Sol, OrbitPlanet = Earth, OrbitMoon = Luna });
        orbit.NextInput(ShipInput.None);
        Press(orbit, MenuKey.Down, MenuKey.Down, MenuKey.Down, MenuKey.Select);   // the orbit menu's Game menu
        Press(orbit, MenuKey.Down, MenuKey.Down, MenuKey.Down, MenuKey.Select);   // Settings
        Press(orbit, MenuKey.Down, MenuKey.Down, MenuKey.Down);
        Assert.Equal(SettingsItem.ChangeShip, orbit.Settings!.Selected);
        Observe(orbit, Ship("h", true, Activity.InnerSystem) with { SystemStar = Sol, InnerPlanet = Earth, ZoomRadius = 1024 });
        Assert.Null(orbit.GameMenu);
        Assert.Null(orbit.Settings);
        // Opened again, they start afresh: on Sound.
        Press(orbit, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select, MenuKey.Down, MenuKey.Down, MenuKey.Down,
            MenuKey.Select);
        Assert.Equal(SettingsItem.Sound, orbit.Settings!.Selected);
    }

    [Fact]
    public void UnderTheHostsOwnPauseTheNameIsRefusedInWordsUnderTheMenuHoldItIsSent()
    {
        var me = InSettings(host: true);
        Observe(me, Ship("h", true), hostPaused: true);
        me.PressMenu(MenuKey.Select);
        Type(me, "Paused");
        me.PressName(TextKey.Select, null);
        Assert.Empty(me.TakeRenames());
        Assert.Contains("The game is paused: the name stays as it was.", me.StatusLines());
        // The solo host's world held for its own menu (the host pause reused): UQM's world stands still meanwhile too.
        me.WorldHeldForMenu = true;
        me.PressMenu(MenuKey.Select);
        Assert.DoesNotContain("The game is paused: the name stays as it was.", me.StatusLines());
        Type(me, "Held");
        me.PressName(TextKey.Select, null);
        Assert.Equal(new[] { (true, "Held") }, me.TakeRenames());
    }

    [Fact]
    public void ALoadInTheSessionKeepsTheNamesMeasureAndTheJoystickAlphabet()
    {
        // Review round 1: the fresh session ForLoadedGame makes keeps what the game set for naming.
        var me = At(Ship("g", false));
        Func<bool, string, bool> fits = (_, text) => text.Length < 2;
        me.NameFits = fits;
        me.Joystick = JoystickAlphabet.Of(new[] { "abc", "ABC", "abc" });
        Assert.NotNull(me.Joystick);
        var fresh = me.ForLoadedGame(2);
        Assert.Same(fits, fresh.NameFits);
        Assert.Same(me.Joystick, fresh.Joystick);
    }

    [Fact]
    public void UnderAStoryPauseTheNameIsRefusedInWords()
    {
        // Review round 1: a talkless time skip (or a story pause's snapshot before its talk) leaves the menus up; the
        // host refuses the rename then, so the client says so and sends nothing.
        var me = InSettings();
        me.PressMenu(MenuKey.Select);   // Change Captain
        me.Observe(new WorldSnapshot(++_frame, 2155, 2, 17, new[] { Ship("g", false) }) { StoryPause = "h" });
        Assert.NotNull(me.NameEntry);
        Type(me, "Kat");
        me.PressName(TextKey.Select, null);
        Assert.Empty(me.TakeRenames());
        Assert.Contains("The story is paused: the name stays as it was.", me.StatusLines());
    }

    [Fact]
    public void AScriptsTypeStepTypesIntoTheNameItsSelectKeepingIt()
    {
        var script = InputScript.Parse("cancel:1,down:1,down:1,select:1,down:1,down:1,down:1,select:1,"
            + "down:1,down:1,select:1,type:Gee,"
            + "menuleft:1,type:h,select:1,none:2");
        Assert.Equal("Gee", script.Steps[11].Typed);
        var me = At(Ship("g", false), script);
        for (int i = 0; i < 18; ++i)
            me.NextInput(ShipInput.None);
        Assert.Equal(new[] { (true, "Gehe") }, me.TakeRenames());
        Assert.Throws<ArgumentException>(() => InputScript.Parse("type:"));
    }

    // ------------------------------------------------------------ the host

    private static HostSession NewHost() =>
        HostSession.New(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), "host", "Host", Systems, TestContent.Shapes);

    [ContentFact]
    public void TheHostTakesAGuestsRenameInHyperspaceAndInOrbitNotOnlyDocked()
    {
        var host = NewHost();
        var world = host.World;
        var log = new List<string>();
        host.Logged += log.Add;
        host.Hello(1, "guest", "Guest", Protocol.Version);
        world.UndockShown("guest");
        world.PutInHyperspace("guest");
        Assert.Equal(Activity.Hyperspace, world.Find("guest")!.Ship.Activity);
        Assert.True(host.GuestRename(1, captain: true, "Ripley", host.Game));
        Assert.True(host.GuestRename(1, captain: false, "Nostromo", host.Game));
        Assert.Equal(("Nostromo", "Ripley"), (world.Find("guest")!.Ship.Name, world.Find("guest")!.CaptainName));
        Assert.Contains("guest renamed: captain \"Ripley\"", log);
        world.PutInOrbit("guest", Sol, Earth, Luna);
        Assert.Equal(Activity.Orbit, world.Find("guest")!.Ship.Activity);
        Assert.True(host.GuestRename(1, captain: false, "Narcissus"));
        Assert.Equal("Narcissus", world.Find("guest")!.Ship.Name);
        // The host's own, wherever it is; a name past UQM's 15 bytes cut; an empty one a name.
        world.PutInHyperspace("host");
        Assert.True(host.Rename("host", "A very long name indeed", null));
        Assert.Equal("A very long nam", world.Host.Ship.Name);
        Assert.True(host.GuestRename(1, captain: true, ""));
        Assert.Equal("", world.Find("guest")!.CaptainName);
        var saved = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.Equal("", saved.Find("guest")!.CaptainName);
        // Refused: another game's (sent before a load), a peer not in the game, and under the host's own pause.
        Assert.False(host.GuestRename(1, captain: true, "Old game", host.Game + 1));
        Assert.False(host.GuestRename(7, captain: true, "Stranger"));
        Assert.True(world.SetHostPause(true));
        Assert.False(host.GuestRename(1, captain: true, "Paused"));
        Assert.Equal("", world.Find("guest")!.CaptainName);
        Assert.Contains("guest's renaming refused: captain \"Paused\"", log);
        world.SetHostPause(false);
    }

    [ContentFact]
    public void TheSoloHostsRenameIsTakenUnderTheMenuHoldAsUqmsWorldStandsStill()
    {
        var host = NewHost();
        host.MenuHold(true);
        Assert.True(host.MenuHeld);
        Assert.True(host.World.HostPaused);
        Assert.True(host.Rename(host.HostId, null, "Kat"));
        Assert.Equal("Kat", host.World.Host.CaptainName);
        host.MenuHold(false);
        // The host's own pause (P) refuses it, as row 12 has it.
        Assert.True(host.TogglePause());
        Assert.False(host.Rename(host.HostId, null, "Paused"));
        Assert.Equal("Kat", host.World.Host.CaptainName);
    }

    [ContentFact]
    public void AStoryPauseRefusesEveryRenameTheSoloHostsMenuHoldToo()
    {
        // Review round 2: what the client's refusal in words (UnderAStoryPauseTheNameIsRefusedInWords) mirrors.
        var host = NewHost();
        var log = new List<string>();
        host.Logged += log.Add;
        host.Hello(1, "guest", "Guest", Protocol.Version);
        string? guestsName = host.World.Find("guest")!.CaptainName, hostsName = host.World.Host.CaptainName;
        Assert.NotNull(host.World.StartStoryPause(host.World.Host, "a test's skip", 1));
        Assert.True(host.World.StoryPaused);
        Assert.False(host.GuestRename(1, captain: true, "Ripley", host.Game));
        Assert.False(host.Rename(host.HostId, null, "Kat"));
        Assert.Contains("guest's renaming refused: captain \"Ripley\"", log);
        Assert.Equal((guestsName, hostsName), (host.World.Find("guest")!.CaptainName, host.World.Host.CaptainName));
        // The story's check comes before the solo host's menu-hold exemption (review round 3: a host with no guest,
        // else the menu doesn't hold the world).
        var solo = NewHost();
        string? soloName = solo.World.Host.CaptainName;
        Assert.NotNull(solo.World.StartStoryPause(solo.World.Host, "a test's skip", 1));
        solo.MenuHold(true);
        Assert.True(solo.MenuHeld && solo.World.HostPaused);
        Assert.False(solo.Rename(solo.HostId, null, "Held"));
        Assert.Equal(soloName, solo.World.Host.CaptainName);
    }

    [ContentFact]
    public void AGuestsRenameOnTheWireReachesEveryClientInTheSnapshot()
    {
        var host = NewHost();
        var world = host.World;
        host.Hello(1, "guest", "Guest", Protocol.Version);
        host.Hello(2, "other", "Other", Protocol.Version);
        world.UndockShown("guest");
        world.UndockShown("other");
        world.PutInHyperspace("guest");
        // The guest's client names its captain through the Settings; what it sends is what the host takes.
        var guest = new PlayerSession(Systems, null, "guest", 32);
        guest.Observe(world.Snapshot());
        Press(guest, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select, MenuKey.Down, MenuKey.Down, MenuKey.Down,
            MenuKey.Select, MenuKey.Down, MenuKey.Down, MenuKey.Select);
        Assert.NotNull(guest.NameEntry);
        Type(guest, "Dallas");
        guest.PressName(TextKey.Select, null);
        foreach (var (captain, name) in guest.TakeRenames())
            Assert.True(host.GuestRename(1, captain, name, guest.Game));
        // A full snapshot and a delta, as the host sends them, decoded by another client.
        var w = new WireWriter();
        var before = world.Snapshot();
        SnapshotCodec.Encode(w, before);
        var full = SnapshotCodec.Decode(w.Written.ToArray());
        Assert.Equal("Dallas", full.Ships.Single(s => s.Id == "guest").CaptainName);
        Assert.True(host.GuestRename(1, captain: false, ""));
        world.Step();
        var next = world.Snapshot();
        w = new WireWriter();
        SnapshotCodec.Encode(w, next, before);
        var delta = SnapshotCodec.Decode(w.Written.ToArray(), full);
        var other = new PlayerSession(Systems, null, "other", 32);
        other.Observe(delta);
        var seen = other.Snapshot!.Ships.Single(s => s.Id == "guest");
        Assert.Equal(("", "Dallas"), (seen.ShipName, seen.CaptainName));   // an empty name sent as one, not as the default
        guest.Observe(delta);
        Assert.Equal("Dallas", guest.Me!.CaptainName);
    }
}
