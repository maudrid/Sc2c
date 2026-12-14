// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Comm;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Starbase;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The game menu (stage 6a item 3): UQM's DoGameOptions (Save, Load, Quit,
/// Settings, Exit, the cursor on Save) and "Really Quit?" (DoConfirmExit:
/// No lit, Left and Right), reached from the hyperspace, system and orbit
/// menus, the host's encounter screen and the starbase's Save/Load, F10
/// asking "Really Quit?" anywhere; a guest's Save and Load refused in words
/// (the stage 6 plan's rule 1); and the solo host's hold (question 6, rule 6).
/// </summary>
[Trait("Topic", "world")]
public class GameMenuTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly SystemCatalog Systems = SystemCatalog.Load(DataDir);
    private const int Sol = 82;

    // ------------------------------------------------------------ the menu's model

    [Fact]
    public void TheMenuIsUqmsFiveEntriesTheCursorOnSaveRoundBothWays()
    {
        var menu = new GameMenu(host: true, GameMenuFrom.Hyperspace);
        Assert.Equal(new[] { GameMenuItem.Save, GameMenuItem.Load, GameMenuItem.Quit, GameMenuItem.Settings, GameMenuItem.Exit },
            GameMenu.Items);
        Assert.Equal(GameMenuItem.Save, menu.Selected);
        Assert.Equal(GameMenuOutcome.Moved, menu.Press(MenuKey.Up));
        Assert.Equal(GameMenuItem.Exit, menu.Selected);
        Assert.Equal(GameMenuOutcome.Moved, menu.Press(MenuKey.Right));
        Assert.Equal(GameMenuItem.Save, menu.Selected);
        menu.Press(MenuKey.Down);
        Assert.Equal(GameMenuItem.Load, menu.Selected);
        menu.Press(MenuKey.Left);
        Assert.Equal(GameMenuItem.Save, menu.Selected);
        // DoMenuChooser has no page keys.
        Assert.Equal(GameMenuOutcome.None, menu.Press(MenuKey.PageDown));
        Assert.Equal(GameMenuOutcome.None, menu.Press(MenuKey.PageUp));
        Assert.Equal(GameMenuItem.Save, menu.Selected);
    }

    [Fact]
    public void EachEntryDoesWhatDoGameOptionsDoesTheHostsSaveAndLoadAlone()
    {
        GameMenuOutcome Chosen(bool host, GameMenuItem item)
        {
            var menu = new GameMenu(host, GameMenuFrom.System);
            while (menu.Selected != item)
                menu.Press(MenuKey.Down);
            return menu.Press(MenuKey.Select);
        }
        Assert.Equal(GameMenuOutcome.Save, Chosen(true, GameMenuItem.Save));
        Assert.Equal(GameMenuOutcome.Load, Chosen(true, GameMenuItem.Load));   // guests in or not: loading in a session (item 4)
        Assert.Equal(GameMenuOutcome.AskQuit, Chosen(true, GameMenuItem.Quit));
        Assert.Equal(GameMenuOutcome.Settings, Chosen(true, GameMenuItem.Settings));
        Assert.Equal(GameMenuOutcome.Closed, Chosen(true, GameMenuItem.Exit));
        // A guest: Save and Load refused, Quit and Settings as the host's.
        Assert.Equal(GameMenuOutcome.HostOnly, Chosen(false, GameMenuItem.Save));
        Assert.Equal(GameMenuOutcome.HostOnly, Chosen(false, GameMenuItem.Load));
        Assert.Equal(GameMenuOutcome.AskQuit, Chosen(false, GameMenuItem.Quit));
        Assert.Equal(GameMenuOutcome.Settings, Chosen(false, GameMenuItem.Settings));
        Assert.Equal(GameMenuOutcome.Closed, Chosen(false, GameMenuItem.Exit));
        // Cancel closes it from any entry.
        var any = new GameMenu(true, GameMenuFrom.Orbit);
        any.Press(MenuKey.Down);
        Assert.Equal(GameMenuOutcome.Closed, any.Press(MenuKey.Cancel));
    }

    [Fact]
    public void ReallyQuitOpensOnNoLeftAndRightLightTheOtherSelectGivesItCancelIsNo()
    {
        var box = new QuitConfirm(fromGameMenu: true);
        Assert.False(box.Yes);
        Assert.Equal(QuitOutcome.No, box.Press(MenuKey.Select));
        box = new QuitConfirm(fromGameMenu: false);
        Assert.Equal(QuitOutcome.None, box.Press(MenuKey.Up));
        Assert.Equal(QuitOutcome.None, box.Press(MenuKey.Down));
        Assert.Equal(QuitOutcome.None, box.Press(MenuKey.PageUp));
        Assert.False(box.Yes);
        Assert.Equal(QuitOutcome.Moved, box.Press(MenuKey.Left));
        Assert.True(box.Yes);
        Assert.Equal(QuitOutcome.Moved, box.Press(MenuKey.Left));
        Assert.False(box.Yes);
        box.Press(MenuKey.Right);
        Assert.Equal(QuitOutcome.Yes, box.Press(MenuKey.Select));
        Assert.Equal(QuitOutcome.No, box.Press(MenuKey.Cancel));   // Yes lit, Cancel is still No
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

    [Fact]
    public void TheHyperspaceMenusGameMenuOpensItOnSaveTheShipWaitingItsSaveAndLoadOpeningTheScreen()
    {
        var me = At(Ship("h", true));
        Press(me, MenuKey.Cancel, MenuKey.Down, MenuKey.Down);   // the hyperspace menu, on Game menu
        Assert.Equal(OrbitMenuItem.GameMenu, me.FlightMenu!.Selected);
        me.PressMenu(MenuKey.Select);
        Assert.Equal((GameMenuFrom.Hyperspace, GameMenuItem.Save, true), (me.GameMenu!.From, me.GameMenu.Selected, me.GameMenu.Host));
        Assert.True(me.HoldsWorld);
        Assert.Equal(ShipInput.None, me.NextInput(ShipInput.Thrust));
        Assert.Contains("The game menu: > Save <  Load  Quit  Settings  Exit", me.StatusLines());
        // Save: the Save screen is the game's to open (once); the menu takes no keys meanwhile.
        me.PressMenu(MenuKey.Select);
        Assert.True(me.SaveScreenUp);
        Assert.True(me.TakeSaveScreen());
        Assert.Null(me.TakeSaveScreen());
        me.PressMenu(MenuKey.Down);
        Assert.Equal(GameMenuItem.Save, me.GameMenu.Selected);
        Assert.DoesNotContain(me.StatusLines(), l => l.StartsWith("The game menu"));
        // Given up: the menu back where it was. Load: the Load screen.
        me.SaveScreenClosed(false);
        Assert.False(me.SaveScreenUp);
        Assert.Equal(GameMenuItem.Save, me.GameMenu.Selected);
        Press(me, MenuKey.Down, MenuKey.Select);
        Assert.False(me.TakeSaveScreen());
        // A save or load made: the game menu closes, back to the hyperspace menu on Game menu (DoGameOptions after
        // PickGame's success; HyperspaceMenu goes on).
        me.SaveScreenClosed(true);
        Assert.Null(me.GameMenu);
        Assert.Equal(OrbitMenuItem.GameMenu, me.FlightMenu!.Selected);
        Assert.False(me.HoldsWorld);
        // Exit and Cancel close it too, back to the menu under it.
        me.PressMenu(MenuKey.Select);
        Assert.NotNull(me.GameMenu);
        Press(me, MenuKey.Up, MenuKey.Select);   // round to Exit
        Assert.Null(me.GameMenu);
        Assert.NotNull(me.FlightMenu);
        me.PressMenu(MenuKey.Select);
        me.PressMenu(MenuKey.Cancel);
        Assert.Null(me.GameMenu);
        Assert.Equal(OrbitMenuItem.GameMenu, me.FlightMenu!.Selected);
    }

    [Fact]
    public void TheSystemAndOrbitMenusOpenItTooEachSayingWhereFrom()
    {
        var sys = At(Ship("h", true, Activity.InnerSystem) with { SystemStar = Sol, InnerPlanet = 2, ZoomRadius = 1024 });
        Press(sys, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select);
        Assert.True(sys.FlightMenu!.InSystem);
        Assert.Equal(GameMenuFrom.System, sys.GameMenu!.From);
        var orbit = At(Ship("h", true, Activity.Orbit) with { SystemStar = Sol, OrbitPlanet = 2, OrbitMoon = 1 });
        orbit.NextInput(ShipInput.None);
        Assert.Equal(OrbitMenuItem.Scan, orbit.OrbitMenu!.Selected);
        Press(orbit, MenuKey.Down, MenuKey.Down, MenuKey.Down);
        Assert.Equal(OrbitMenuItem.GameMenu, orbit.OrbitMenu.Selected);
        orbit.PressMenu(MenuKey.Select);
        Assert.Equal((GameMenuFrom.Orbit, GameMenuItem.Save), (orbit.GameMenu!.From, orbit.GameMenu.Selected));
        // Its keys are the game menu's, not the orbit menu's.
        orbit.PressMenu(MenuKey.Down);
        Assert.Equal(OrbitMenuItem.GameMenu, orbit.OrbitMenu.Selected);
        Assert.Equal(GameMenuItem.Load, orbit.GameMenu.Selected);
        orbit.PressMenu(MenuKey.Cancel);
        Assert.Null(orbit.GameMenu);
        Assert.Equal("", orbit.OrbitMessage);   // no "comes in a later stage" any more
    }

    [Fact]
    public void TheStarbasesSaveLoadOpensItAsTheViewCountsOneMoreTheStarbaseGettingNoKeysMeanwhile()
    {
        var docked = Ship("g", false, Activity.Starbase) with { SystemStar = Sol, InnerPlanet = 2 };
        var me = At(docked);
        var outfit = new StarbaseView(StarbaseScreen.Outfit, StarbaseMenu.OutfitStarship, OutfitMenu.SaveLoad, 0, false, 0,
            YardMode.Menu, ShipyardMenu.Flagship, "", 0) { GameMenus = 2 };
        me.ShowStarbase(outfit);   // the first view a player is shown opens nothing, whatever it counts
        Assert.Null(me.GameMenu);
        me.PressMenu(MenuKey.Select);
        Assert.Equal(new[] { MenuKey.Select }, me.TakeStarbaseKeys());   // the host runs the starbase's screens
        me.ShowStarbase(outfit with { GameMenus = 3 });
        Assert.Equal((GameMenuFrom.Starbase, GameMenuItem.Save, false), (me.GameMenu!.From, me.GameMenu.Selected, me.GameMenu.Host));
        Press(me, MenuKey.Down, MenuKey.Select);
        Assert.Empty(me.TakeStarbaseKeys());
        Assert.Equal("Only the host loads a game.", me.GameMenuMessage);
        me.ShowStarbase(outfit with { GameMenus = 3, Refusals = 0 });   // unchanged: still up
        Assert.NotNull(me.GameMenu);
        me.PressMenu(MenuKey.Cancel);
        Assert.Null(me.GameMenu);
        Assert.Empty(me.TakeStarbaseKeys());
        me.PressMenu(MenuKey.Down);
        Assert.Equal(new[] { MenuKey.Down }, me.TakeStarbaseKeys());
        // Leaving outfitting closes it.
        me.ShowStarbase(outfit with { GameMenus = 4 });
        Assert.NotNull(me.GameMenu);
        me.ShowStarbase(outfit with { Screen = StarbaseScreen.Menu, GameMenus = 4 });
        me.NextInput(ShipInput.None);
        Assert.Null(me.GameMenu);
    }

    [Fact]
    public void AGuestsSaveAndLoadAreRefusedInWordsItsSettingsOpenAndItsQuitAsksAsTheHosts()
    {
        var me = At(Ship("g", false));
        Press(me, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select);
        Assert.False(me.GameMenu!.Host);
        me.PressMenu(MenuKey.Select);
        Assert.Equal("Only the host saves the game.", me.GameMenuMessage);
        Assert.Contains("Only the host saves the game.", me.StatusLines());
        Assert.False(me.SaveScreenUp);
        Assert.Null(me.TakeSaveScreen());
        Press(me, MenuKey.Down, MenuKey.Select);
        Assert.Equal("Only the host loads a game.", me.GameMenuMessage);
        Assert.Null(me.TakeSaveScreen());
        Press(me, MenuKey.Down, MenuKey.Down, MenuKey.Select);
        Assert.Equal(GameMenuItem.Settings, me.GameMenu.Selected);
        Assert.NotNull(me.Settings);   // the in-game Settings (stage 6a item 8), a guest's too
        Assert.Equal("", me.GameMenuMessage);
        me.PressMenu(MenuKey.Cancel);   // back to the game menu, on Settings
        Assert.Null(me.Settings);
        Assert.Equal(GameMenuItem.Settings, me.GameMenu.Selected);
        Press(me, MenuKey.Up, MenuKey.Select);
        Assert.NotNull(me.QuitBox);
        Assert.Equal("", me.GameMenuMessage);
    }

    [Fact]
    public void TheHostsLoadOpensTheLoadScreenWithGuestsInAsWithoutThem()
    {
        // Loading in a session (item 4): the host's Load isn't refused while guests are in (item 3 refused it).
        foreach (int guests in new[] { 1, 0 })
        {
            var me = At(Ship("h", true));
            me.GuestCount = () => guests;
            Press(me, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select, MenuKey.Down, MenuKey.Select);
            Assert.Equal("", me.GameMenuMessage);
            Assert.False(me.TakeSaveScreen());   // the Load screen
            Assert.True(me.SaveScreenUp);
            // A load made closes the game menu, saying so.
            var log = new List<string>();
            me.Logged += log.Add;
            me.SaveScreenClosed(true);
            Assert.Null(me.GameMenu);
            Assert.Contains("The game menu closed, the game loaded", log);
        }
    }

    [Fact]
    public void ReallyQuitFromTheMenuOpensOnNoNoGoesBackToTheMenuYesEndsTheGameOnce()
    {
        var me = At(Ship("h", true));
        Press(me, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select, MenuKey.Down, MenuKey.Down);
        Assert.Equal(GameMenuItem.Quit, me.GameMenu!.Selected);
        me.PressMenu(MenuKey.Select);
        Assert.True(me.QuitBox!.FromGameMenu);
        Assert.False(me.QuitBox.Yes);
        Assert.Contains("Really Quit?   Yes   > No <", me.StatusLines());
        // A held Enter's repeats don't answer it.
        me.PressMenu(MenuKey.Select, repeat: true);
        Assert.NotNull(me.QuitBox);
        me.PressMenu(MenuKey.Down);   // nothing
        Assert.False(me.QuitBox!.Yes);
        me.PressMenu(MenuKey.Select);   // No
        Assert.Null(me.QuitBox);
        Assert.False(me.TakeQuit());
        Assert.Equal(GameMenuItem.Quit, me.GameMenu.Selected);   // back on Quit
        Press(me, MenuKey.Select, MenuKey.Right);
        Assert.Contains("Really Quit?   > Yes <   No", me.StatusLines());
        me.PressMenu(MenuKey.Cancel);   // Cancel is No, Yes lit or not
        Assert.False(me.TakeQuit());
        Press(me, MenuKey.Select, MenuKey.Left, MenuKey.Select);
        Assert.True(me.TakeQuit());
        Assert.False(me.TakeQuit());
    }

    [Fact]
    public void F10AsksReallyQuitAnywhereForAnyoneItTakingEveryKeyTheShipWaiting()
    {
        // In flight with no menu: its Esc is the box's No, not the hyperspace menu's.
        var me = At(Ship("g", false));
        Assert.True(me.AskQuit());
        Assert.False(me.AskQuit());   // up already
        Assert.False(me.QuitBox!.FromGameMenu);
        Assert.True(me.HoldsWorld);
        Assert.Equal(ShipInput.None, me.NextInput(ShipInput.Thrust));
        me.PressMenu(MenuKey.Cancel);
        Assert.Null(me.QuitBox);
        Assert.Null(me.FlightMenu);
        Assert.Equal(ShipInput.Thrust, me.NextInput(ShipInput.Thrust));
        // Over the game menu: No goes back to it.
        Press(me, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select);
        me.AskQuit();
        me.PressMenu(MenuKey.Down);
        Assert.Equal(GameMenuItem.Save, me.GameMenu!.Selected);
        me.PressMenu(MenuKey.Select);
        Assert.NotNull(me.GameMenu);
        // Over the intro, which takes no key meanwhile.
        var watcher = At(Ship("w", false));
        watcher.PlayIntro();
        watcher.AskQuit();
        Press(watcher, MenuKey.Right, MenuKey.Select);
        Assert.True(watcher.TakeQuit());
        Assert.Empty(watcher.TakeEndingKeys());
        // A script's f10 step asks it too.
        var scripted = At(Ship("s", false), InputScript.Parse("f10+menuright:1,select:1"));
        scripted.NextInput(ShipInput.None);
        Assert.True(scripted.QuitBox!.Yes);
        scripted.NextInput(ShipInput.None);
        Assert.True(scripted.TakeQuit());
    }

    [Fact]
    public void AScriptsGuestsStepWaitsForExactlyThatManyGuests()
    {
        // The network test's host waits on its guests' joining and leaving, not on time (review round 1).
        int guests = 0;
        var script = InputScript.Parse("guests:2,select:1,guests:0,cancel:1");
        Assert.Null(script.Steps[0].Key);
        Assert.Equal(2, script.Steps[0].WaitGuests);
        var me = At(Ship("h", true), script);
        me.GuestCount = () => guests;
        for (int i = 0; i < 5; ++i)
            Assert.Equal(ShipInput.None, me.NextInput(ShipInput.Thrust));
        guests = 1;
        me.NextInput(ShipInput.None);
        Assert.Null(me.FlightMenu);
        guests = 2;
        me.NextInput(ShipInput.None);   // select: nothing open, nothing happens
        me.NextInput(ShipInput.None);   // guests:0, waiting
        guests = 3;
        me.NextInput(ShipInput.None);
        Assert.False(script.Done);
        guests = 0;
        me.NextInput(ShipInput.None);   // cancel: the hyperspace menu
        Assert.NotNull(me.FlightMenu);
        Assert.True(script.Done);
        // Without a count (a guest's script), it waits for ever.
        var guest = InputScript.Parse("guests:0,select:1");
        guest.Next(out _);
        guest.Next(out _);
        Assert.False(guest.Done);
        foreach (var bad in new[] { "guests:-1", "guests:x" })
            Assert.Throws<ArgumentException>(() => InputScript.Parse(bad));
    }

    [Fact]
    public void TheGameMenuClosesWithWhatItWasOpenedFromTheSaveScreenWithIt()
    {
        var me = At(Ship("h", true));
        Press(me, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select, MenuKey.Select);
        Assert.True(me.SaveScreenUp);
        // A meeting takes the ship out of flight (a guest's world runs on): the hyperspace menu closes, the game menu
        // and the save screen it opened with it.
        Observe(me, Ship("h", true, Activity.Talk));
        Assert.Null(me.FlightMenu);
        Assert.Null(me.GameMenu);
        Assert.False(me.SaveScreenUp);
        Assert.False(me.HoldsWorld);
        // The game over too.
        var orbit = At(Ship("h", true, Activity.Orbit) with { SystemStar = Sol, OrbitPlanet = 2, OrbitMoon = 1 });
        orbit.NextInput(ShipInput.None);
        Press(orbit, MenuKey.Down, MenuKey.Down, MenuKey.Down, MenuKey.Select);
        Assert.NotNull(orbit.GameMenu);
        Observe(orbit, Ship("h", true, Activity.InnerSystem) with { SystemStar = Sol, InnerPlanet = 2, ZoomRadius = 1024 });
        Assert.Null(orbit.GameMenu);
    }

    [Fact]
    public void F10sQuestionAskedOverTheMenuOutlivesIt()
    {
        // The game menu up, F10 asks "Really Quit?" (its own, not the menu's); a story talk closes the menu, not the box.
        var me = At(Ship("h", true));
        Press(me, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select);
        Assert.NotNull(me.GameMenu);
        Assert.True(me.AskQuit());
        Assert.False(me.QuitBox!.FromGameMenu);
        me.Observe(new WorldSnapshot(++_frame, 2155, 2, 17, new[] { Ship("h", true) }) { StoryPause = "h" });
        me.ShowTalk(new TalkView(VisitStep.Story, "starbas", new[] { "..." }, new[] { "Yes", "No" }, Replier: "h"));
        Assert.Equal(PlayerScreen.Comm, me.Screen);
        Assert.Null(me.GameMenu);
        Assert.NotNull(me.QuitBox);
    }

    [Fact]
    public void AStoryTalkShownOverTheMenuOrARescueOfferedClosesItAndTheQuestionItAskedF10sStaying()
    {
        // A guest's story talk, shown to everyone, over the host's game menu (the host has a guest, so the world ran on):
        // the menu and the "Really Quit?" it asked go, the talk's keys the talk's.
        var me = At(Ship("h", true));
        Press(me, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select, MenuKey.Down, MenuKey.Down, MenuKey.Select);
        Assert.True(me.QuitBox!.FromGameMenu);
        me.Observe(new WorldSnapshot(++_frame, 2155, 2, 17, new[] { Ship("h", true) }) { StoryPause = "h" });
        Assert.NotNull(me.GameMenu);   // the pause alone, its talk not yet here: the screen as it was
        me.ShowTalk(new TalkView(VisitStep.Story, "starbas", new[] { "..." }, new[] { "Yes", "No" }, Replier: "h"));
        Assert.Equal(PlayerScreen.Comm, me.Screen);
        Assert.Null(me.GameMenu);
        Assert.Null(me.QuitBox);
        Assert.False(me.HoldsWorld);
        me.PressMenu(MenuKey.Down);
        Assert.Equal(1, me.ReplyCursor);   // the talk's
        // F10's own box stays over a talk.
        Assert.True(me.AskQuit());
        me.ShowTalk(new TalkView(VisitStep.Story, "starbas", new[] { "...", "More" }, new[] { "Yes", "No" }, Replier: "h"));
        Assert.NotNull(me.QuitBox);

        // Over the orbit menu likewise.
        var orbit = At(Ship("h", true, Activity.Orbit) with { SystemStar = Sol, OrbitPlanet = 2, OrbitMoon = 1 });
        orbit.NextInput(ShipInput.None);
        Press(orbit, MenuKey.Down, MenuKey.Down, MenuKey.Down, MenuKey.Select);
        Assert.NotNull(orbit.GameMenu);
        orbit.Observe(new WorldSnapshot(++_frame, 2155, 2, 17, new[] { Ship("h", true, Activity.Orbit) with { SystemStar = Sol, OrbitPlanet = 2, OrbitMoon = 1 } }) { StoryPause = "g" });
        orbit.ShowTalk(new TalkView(VisitStep.Story, "starbas", new[] { "..." }, Array.Empty<string>(), Replier: "g"));
        Assert.Null(orbit.GameMenu);

        // A rescue offered: its screen has the keys, the menu and its Save screen gone.
        var wreck = At(Ship("g", false));
        Press(wreck, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select);
        Assert.NotNull(wreck.GameMenu);
        wreck.ShowBattleNotice(new BattleNotice(BattleNoticeKind.RescueOffer, Other: "g2"));
        Assert.NotNull(wreck.Rescue);
        Assert.Null(wreck.GameMenu);
    }

    [Fact]
    public void TheEncounterScreensMenuClosesWhenTheMeetingMovesOnOrAStoryPauseComes()
    {
        PlayerSession AtMeeting()
        {
            var s = At(Ship("h", true, Activity.Talk));
            s.ShowMeeting(new MeetingView(1, MeetingStep.Encounter, "SPATHI_SHIP", new[] { new EnemyFleetShip("spathi", 30) }));
            Press(s, MenuKey.Up, MenuKey.Select);
            Assert.Equal(GameMenuFrom.Encounter, s.GameMenu!.From);
            return s;
        }
        // The meeting moving on to its talk.
        var talk = AtMeeting();
        talk.ShowMeeting(new MeetingView(1, MeetingStep.Talk, "SPATHI_SHIP", new[] { new EnemyFleetShip("spathi", 30) }));
        Assert.Null(talk.GameMenu);
        // A story pause (another's story talk) with the screen still up under it.
        var paused = AtMeeting();
        paused.Observe(new WorldSnapshot(++_frame, 2155, 2, 17, new[] { Ship("h", true, Activity.Talk) }) { StoryPause = "g" });
        Assert.Equal(PlayerScreen.Encounter, paused.Screen);
        Assert.Null(paused.GameMenu);
        // The meeting gone.
        var gone = AtMeeting();
        gone.ShowMeeting(null);
        Assert.Null(gone.GameMenu);
        // Still there: kept.
        var kept = AtMeeting();
        kept.ShowMeeting(new MeetingView(1, MeetingStep.Encounter, "SPATHI_SHIP", new[] { new EnemyFleetShip("spathi", 29) }));
        kept.NextInput(ShipInput.None);
        Assert.NotNull(kept.GameMenu);
    }

    [Fact]
    public void TheStatusSaysTheGameWaitsNotThatItsPausedWhileTheSoloHostsWorldIsHeld()
    {
        var me = At(Ship("h", true));
        Press(me, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select);
        Observe(me, Ship("h", true), hostPaused: true);
        me.WorldHeldForMenu = true;
        var lines = me.StatusLines();
        Assert.Contains("The game waits while you have the game menu or \"Really Quit?\" up.", lines);
        Assert.DoesNotContain(lines, l => l.StartsWith("PAUSED"));
        Assert.Contains("F10: quit", lines);
        Assert.DoesNotContain("", lines);   // no message yet, no empty line for it
        // Nothing to give from the menu.
        me.ToggleTrade();
        Assert.Null(me.Trade);
    }

    // ------------------------------------------------------------ the solo host's hold

    private static HostSession NewHost() =>
        HostSession.New(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), "host", "Host", Systems, TestContent.Shapes);

    [ContentFact]
    public void ASoloHostsWorldIsHeldWhileTheGameMenuIsUpUnderThePauseItLifts()
    {
        var host = NewHost();
        var log = new List<string>();
        host.Logged += log.Add;
        for (int i = 0; i < 4; ++i)
            host.Step(ShipInput.Thrust);
        host.MenuHold(true);
        Assert.True(host.MenuHeld);
        Assert.True(host.World.HostPaused);
        var clock = (host.World.Clock.Day, host.World.Clock.FramesIntoDay);
        var at = (host.World.Host.Ship.Flight.LogX, host.World.Host.Ship.Flight.LogY);
        long frame = host.World.Frame;
        for (int i = 0; i < 24; ++i)
        {
            host.MenuHold(true);
            host.Step(ShipInput.Thrust);
        }
        Assert.Equal(frame + 24, host.World.Frame);
        Assert.Equal(clock, (host.World.Clock.Day, host.World.Clock.FramesIntoDay));
        Assert.Equal(at, (host.World.Host.Ship.Flight.LogX, host.World.Host.Ship.Flight.LogY));
        // The pause key can't lift it meanwhile.
        Assert.False(host.TogglePause());
        Assert.True(host.World.HostPaused);
        // The menu closed: the hold lifts, the world goes on.
        host.MenuHold(false);
        Assert.False(host.MenuHeld);
        Assert.False(host.World.HostPaused);
        Assert.Contains("The game waits while the host has the game menu or \"Really Quit?\" up", log);
        Assert.Contains("The game goes on", log);
    }

    [ContentFact]
    public void NoHoldOnceTheGameIsOver()
    {
        var host = NewHost();
        host.World.SetDevice("host", "UTWIG_BOMB_ON_SHIP");
        host.World.Story!.Set("UTWIG_BOMB", 1);
        int bomb = Crateris.Core.Story.StoryRules.Load(DataDir).Devices.All.Single(d => d.Name == "UTWIG_BOMB_DEVICE").Id;
        Assert.Equal(DeviceOutcome.Used, host.UseDevice("host", bomb));
        Assert.True(host.World.GameOver);
        host.MenuHold(true);
        Assert.False(host.MenuHeld);
        Assert.False(host.World.HostPaused);
    }

    [ContentFact]
    public void TheHostsOwnPauseIsLeftAsItIs()
    {
        var host = NewHost();
        Assert.True(host.TogglePause());
        host.MenuHold(true);
        Assert.False(host.MenuHeld);   // paused already: the host's pause stands
        host.MenuHold(false);
        Assert.True(host.World.HostPaused);
    }

    [ContentFact]
    public void NoHoldWithAGuestInAGuestJoiningLiftsItAndOneWatchingTheirIntroCounts()
    {
        var host = NewHost();
        host.Hello(3, "guest", "Guest", Protocol.Version);
        host.MenuHold(true);
        Assert.False(host.MenuHeld);
        Assert.False(host.World.HostPaused);
        host.GuestLeft(3);
        host.MenuHold(true);
        Assert.True(host.MenuHeld);
        // A guest joins meanwhile: the hold lifts at the next frame, the menu still up.
        host.Hello(4, "guest", "Guest", Protocol.Version);
        host.MenuHold(true);
        Assert.False(host.MenuHeld);
        Assert.False(host.World.HostPaused);
        host.GuestLeft(4);
        // One watching their intro is present: no hold.
        host.Hello(5, "watcher", "Watcher", Protocol.Version, intro: true);
        Assert.True(host.WatchingIntro(5));
        host.MenuHold(true);
        Assert.False(host.MenuHeld);
        Assert.False(host.World.HostPaused);
    }
}
