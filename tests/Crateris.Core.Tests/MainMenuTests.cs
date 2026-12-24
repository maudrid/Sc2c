// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The main menu and the program's flow between games (stage 6a item 5):
/// UQM's title (3 s or a key), RestartMenu's black and fade, DoRestart's
/// five entries with Up and Down wrapping, Left and Right counting as input,
/// the 20 s idle timeout to the title and Credits (FALSE) and back with the
/// cursor on New Game, each entry's outcome, New Game's choice (host or
/// join, cancel back), the popups (DoPopupWindow: Select or Cancel), Load
/// Game's screen and its cancel, a game's end back at the menu with its
/// message; Setup (stage 6a item 7) opened over the menu with no fade, its
/// leave back on Setup, a key bound through the menu, the start's message;
/// and the --menu-script.
/// </summary>
[Trait("Topic", "world")]
public class MainMenuTests
{
    private const int Frame = MainMenu.OneSecond / 24;   // a physics frame's ticks

    // Runs the flow on from wherever it is to the menu taking keys, a frame at a time.
    private static void ToMenu(MainMenu menu)
    {
        for (int i = 0; i < 1000 && menu.Phase != MainMenuPhase.Menu; ++i)
            menu.Advance(Frame);
        Assert.Equal(MainMenuPhase.Menu, menu.Phase);
    }

    private static MainMenu AtMenu()
    {
        var menu = MainMenu.AtStart();
        menu.Press(null);
        ToMenu(menu);
        return menu;
    }

    // ------------------------------------------------------------ the title and the fades

    [Fact]
    public void TheProgramStartsAtTheTitleWhichWaitsThreeSecondsThenFadesToTheMenu()
    {
        var menu = MainMenu.AtStart();
        Assert.Equal(MainMenuPhase.Title, menu.Phase);
        Assert.True(menu.ShowsTitle && !menu.ShowsMenu && menu.TakesKeys);
        Assert.Equal(1.0, menu.Black);   // fading in from black over half a second
        menu.Advance(MainMenu.FadeTicks / 2);
        Assert.Equal(0.5, menu.Black, 3);
        menu.Advance(MainMenu.TitleTicks - MainMenu.FadeTicks / 2 - 1);
        Assert.Equal(MainMenuPhase.Title, menu.Phase);
        Assert.Equal(0.0, menu.Black);
        menu.Advance(1);   // 3 s: SplashScreen's WaitForAnyButton times out
        Assert.Equal(MainMenuPhase.TitleOut, menu.Phase);
        Assert.False(menu.TakesKeys);
        menu.Advance(MainMenu.FadeTicks);
        Assert.Equal(MainMenuPhase.Black, menu.Phase);   // RestartMenu's half second to black
        Assert.Equal(1.0, menu.Black);
        menu.Advance(MainMenu.FadeTicks);
        Assert.Equal(MainMenuPhase.MenuIn, menu.Phase);   // DoRestart's first pass fades the menu in
        Assert.True(menu.ShowsMenu && !menu.TakesKeys);
        menu.Advance(MainMenu.FadeTicks);
        Assert.Equal(MainMenuPhase.Menu, menu.Phase);
        Assert.True(menu.TakesKeys);
        Assert.Equal(0.0, menu.Black);
        Assert.Equal(MainMenuItem.NewGame, menu.Selected);
    }

    [Fact]
    public void AnyKeyEndsTheTitleButKeysDuringTheFadesDoNothing()
    {
        var menu = MainMenu.AtStart();
        menu.Advance(Frame);
        Assert.Equal(MainMenuPress.Closed, menu.Press(null));   // any key, not only a menu key
        Assert.Equal(MainMenuPhase.TitleOut, menu.Phase);
        foreach (var key in Enum.GetValues<MenuKey>())
            Assert.Equal(MainMenuPress.None, menu.Press(key));
        menu.Advance(MainMenu.FadeTicks * 2);
        Assert.Equal(MainMenuPhase.MenuIn, menu.Phase);
        Assert.Equal(MainMenuPress.None, menu.Press(MenuKey.Down));
        Assert.Equal(MainMenuItem.NewGame, menu.Selected);
        menu.Advance(MainMenu.FadeTicks);
        Assert.Equal(MainMenuPress.None, menu.Press(null));   // on the menu, a key that isn't a menu key does nothing
        Assert.Equal(MainMenuPress.Moved, menu.Press(MenuKey.Down));
    }

    // ------------------------------------------------------------ the cursor

    [Fact]
    public void UpAndDownWrapRoundUqmsFiveEntriesTheLitFrameOneOn()
    {
        Assert.Equal(new[] { MainMenuItem.NewGame, MainMenuItem.LoadGame, MainMenuItem.SuperMelee, MainMenuItem.Setup, MainMenuItem.Quit },
            MainMenu.Items);
        var menu = AtMenu();
        Assert.Equal(MainMenuPress.Moved, menu.Press(MenuKey.Up));
        Assert.Equal(MainMenuItem.Quit, menu.Selected);   // START_NEW_GAME's Up is QUIT_GAME
        Assert.Equal(MainMenuPress.Moved, menu.Press(MenuKey.Down));
        Assert.Equal(MainMenuItem.NewGame, menu.Selected);   // QUIT_GAME's Down is START_NEW_GAME
        foreach (var want in new[] { MainMenuItem.LoadGame, MainMenuItem.SuperMelee, MainMenuItem.Setup, MainMenuItem.Quit, MainMenuItem.NewGame })
        {
            menu.Press(MenuKey.Down);
            Assert.Equal(want, menu.Selected);
        }
        // Left, Right, Cancel and the page keys move nothing (DoRestart has none).
        foreach (var key in new[] { MenuKey.Left, MenuKey.Right, MenuKey.Cancel, MenuKey.PageUp, MenuKey.PageDown })
        {
            Assert.Equal(MainMenuPress.None, menu.Press(key));
            Assert.Equal(MainMenuItem.NewGame, menu.Selected);
            Assert.Equal(MainMenuPhase.Menu, menu.Phase);
        }
        Assert.Equal(1, Crateris.Presentation.MainMenuDrawing.LitFrame(MainMenuItem.NewGame));   // DrawRestartMenu: NewState + 1
        Assert.Equal(5, Crateris.Presentation.MainMenuDrawing.LitFrame(MainMenuItem.Quit));
    }

    [Fact]
    public void AMouseButtonOnTheMenuSaysTheMouseDoesNothingAndNowhereElse()
    {
        const string said = "Mouse input is not supported in UQM.";
        var menu = MainMenu.AtStart();
        Assert.False(menu.Click(said));   // the title: WaitForAnyButton takes keys alone
        menu.Press(null);
        Assert.False(menu.Click(said));   // fading
        menu = AtMenu();
        menu.Press(MenuKey.Down);
        menu.TakeSounds();
        menu.Advance(MainMenu.IdleTicks - 100);
        Assert.True(menu.Click(said));
        Assert.Equal((MainMenuBox.Popup, said, MainMenuItem.LoadGame), (menu.Box, menu.PopupText, menu.Selected));
        Assert.False(menu.Click(said));   // a loop of its own, which reads no mouse
        Assert.Equal(MainMenuPress.Closed, menu.Press(MenuKey.Select));
        Assert.Equal((MainMenuBox.None, MainMenuItem.LoadGame, 0L), (menu.Box, menu.Selected, menu.IdleTicksCounted));
        Assert.Empty(menu.TakeSounds());
        menu.Press(MenuKey.Up);
        menu.Press(MenuKey.Select);
        Assert.False(menu.Click(said));   // over New Game's choice
        Assert.Equal(MainMenuBox.NewGame, menu.Box);
    }

    // ------------------------------------------------------------ the idle timeout

    [Fact]
    public void TwentySecondsIdleWaitsTheMusicFadesAndPlaysTheTitleAndTheCreditsThenTheMenuOnNewGame()
    {
        var menu = AtMenu();
        menu.Press(MenuKey.Down);
        menu.Press(MenuKey.Down);   // on Super Melee, the idle count starting again
        Assert.Equal(0, menu.IdleTicksCounted);
        menu.Advance(MainMenu.IdleTicks);
        Assert.Equal(MainMenuPhase.Menu, menu.Phase);   // GetTimeCounter () - LastInputTime > InactTimeOut: not yet at 20 s
        menu.Advance(1);
        Assert.Equal(MainMenuPhase.IdleWait, menu.Phase);
        Assert.True(menu.ShowsMenu && !menu.TakesKeys);
        Assert.Equal(MainMenuPress.None, menu.Press(MenuKey.Down));
        menu.Advance(MainMenu.IdleMusicTicks - 1);
        Assert.Equal(MainMenuPhase.IdleWait, menu.Phase);   // FadeMusic (0, ONE_SECOND)
        menu.Advance(1);
        Assert.Equal(MainMenuPhase.IdleOut, menu.Phase);
        menu.Advance(MainMenu.FadeTicks / 2);
        Assert.Equal(0.5, menu.Black, 3);
        menu.Advance(MainMenu.FadeTicks / 2);
        Assert.Equal(MainMenuPhase.Title, menu.Phase);   // SplashScreen (0)
        Assert.True(menu.IdleRound);
        menu.Press(null);   // a key ends the title as at the start
        menu.Advance(MainMenu.FadeTicks);
        Assert.Equal(MainMenuPhase.Credits, menu.Phase);   // Credits (FALSE), the client's to run
        Assert.False(menu.ShowsMenu || menu.ShowsTitle || menu.TakesKeys);
        menu.Advance(MainMenu.OneSecond * 600);
        Assert.Equal(MainMenuPhase.Credits, menu.Phase);   // as long as they run
        menu.CreditsOver();
        Assert.Equal(MainMenuPhase.Black, menu.Phase);
        Assert.False(menu.IdleRound);
        ToMenu(menu);
        Assert.Equal(MainMenuItem.NewGame, menu.Selected);   // TryStartGame's fresh menu state
    }

    [Fact]
    public void TheIdleTitleTimesOutToTheCreditsToo()
    {
        var menu = AtMenu();
        Assert.Equal(MainMenu.FadeTicks, menu.IdleTicksCounted);   // counted from the fade in's start
        menu.Advance(MainMenu.IdleTicks + 1 - MainMenu.FadeTicks + MainMenu.IdleMusicTicks + MainMenu.FadeTicks);
        Assert.Equal(MainMenuPhase.Title, menu.Phase);
        menu.Advance(MainMenu.TitleTicks - 1);
        Assert.Equal(MainMenuPhase.Title, menu.Phase);
        menu.Advance(1 + MainMenu.FadeTicks);   // a phase's end goes on into the next
        Assert.Equal(MainMenuPhase.Credits, menu.Phase);
    }

    [Fact]
    public void LeftRightUpDownAndAClosedBoxCountAsInputButCancelAndOtherKeysDoNot()
    {
        foreach (var key in new[] { MenuKey.Left, MenuKey.Right, MenuKey.Up, MenuKey.Down })
        {
            var menu = AtMenu();
            menu.Advance(MainMenu.IdleTicks - 100 - menu.IdleTicksCounted);
            menu.Press(key);
            Assert.Equal(0, menu.IdleTicksCounted);
            menu.Advance(MainMenu.IdleTicks);
            Assert.Equal(MainMenuPhase.Menu, menu.Phase);
            menu.Advance(1);
            Assert.Equal(MainMenuPhase.IdleWait, menu.Phase);
        }
        foreach (var key in new MenuKey?[] { MenuKey.Cancel, MenuKey.PageUp, MenuKey.PageDown, null })
        {
            var menu = AtMenu();
            menu.Advance(MainMenu.IdleTicks - 100 - menu.IdleTicksCounted);
            menu.Press(key);
            menu.Advance(100);
            Assert.Equal(MainMenuPhase.Menu, menu.Phase);
            menu.Advance(1);
            Assert.Equal(MainMenuPhase.IdleWait, menu.Phase);
        }
        // A box up holds the count (UQM's popup is a loop of its own); closing it counts as input.
        var boxed = AtMenu();
        boxed.Advance(MainMenu.IdleTicks - 100 - boxed.IdleTicksCounted);
        boxed.Tell("Not saved.");   // 100 ticks short of the timeout
        Assert.Equal(MainMenuBox.Popup, boxed.Box);
        Assert.Equal(MainMenu.IdleTicks - 100, boxed.IdleTicksCounted);
        boxed.Advance(MainMenu.IdleTicks * 3);
        Assert.Equal(MainMenuPhase.Menu, boxed.Phase);
        Assert.Equal(MainMenu.IdleTicks - 100, boxed.IdleTicksCounted);   // not counted while it's up
        boxed.Press(MenuKey.Cancel);
        Assert.Equal(0, boxed.IdleTicksCounted);
        boxed.Advance(MainMenu.IdleTicks);
        Assert.Equal(MainMenuPhase.Menu, boxed.Phase);
        boxed.Advance(1);
        Assert.Equal(MainMenuPhase.IdleWait, boxed.Phase);
    }

    // ------------------------------------------------------------ the entries

    [Fact]
    public void NewGameAsksHostOrJoinHostLeadingToANewGameUnderTheHostScreenJoinToTheJoinScreenCancelBack()
    {
        var menu = AtMenu();
        Assert.Equal(MainMenuPress.Opened, menu.Press(MenuKey.Select));
        Assert.Equal(MainMenuBox.NewGame, menu.Box);
        Assert.False(menu.JoinLit);   // Host lit as it opens
        Assert.Equal(MainMenuPress.Moved, menu.Press(MenuKey.Right));
        Assert.True(menu.JoinLit);
        Assert.Equal(MainMenuPress.Moved, menu.Press(MenuKey.Left));
        Assert.False(menu.JoinLit);
        menu.Press(MenuKey.Down);
        Assert.True(menu.JoinLit);
        Assert.Equal(MainMenuItem.NewGame, menu.Selected);   // the box has the keys
        // Join: the join screen over the menu (stage 6a item 6), its Cancel back on the menu.
        Assert.Equal(MainMenuPress.Opened, menu.Press(MenuKey.Select));
        Assert.Equal(MainMenuBox.Join, menu.Box);
        Assert.Equal((JoinState.Lines, JoinWidget.Host), (menu.Join!.State, menu.Join.Focus));
        Assert.Equal(MainMenuPress.Moved, menu.Press(MenuKey.Down));   // the join screen has the keys
        Assert.Equal(JoinWidget.Port, menu.Join.Focus);
        Assert.Equal(MainMenuPress.Closed, menu.Press(MenuKey.Cancel));
        Assert.Equal((MainMenuBox.None, MainMenuItem.NewGame, MainMenuPhase.Menu), (menu.Box, menu.Selected, menu.Phase));
        Assert.Null(menu.Join);
        // Cancel goes back to the menu.
        menu.Press(MenuKey.Select);
        Assert.Equal(MainMenuPress.Closed, menu.Press(MenuKey.Cancel));
        Assert.Equal(MainMenuBox.None, menu.Box);
        // Host: the menu fades out, then a new game.
        menu.Press(MenuKey.Select);
        Assert.Equal(MainMenuPress.Chosen, menu.Press(MenuKey.Select));
        Assert.Equal((MainMenuPhase.Leaving, MainMenuOutcome.HostNewGame, MainMenuBox.None), (menu.Phase, menu.Outcome, menu.Box));
        Assert.Equal(MainMenuPress.None, menu.Press(MenuKey.Up));
        menu.Advance(MainMenu.FadeTicks - 1);
        Assert.Equal(MainMenuPhase.Leaving, menu.Phase);
        menu.Advance(1);
        // The host screen over black (stage 6a item 6): no keys until the client has started the game and given it.
        Assert.Equal((MainMenuPhase.Host, MainMenuOutcome.HostNewGame, 1.0), (menu.Phase, menu.Outcome, menu.Black));
        Assert.False(menu.TakesKeys || menu.ShowsMenu || menu.ShowsTitle);
        Assert.Equal(MainMenuPress.None, menu.Press(MenuKey.Select));
        menu.Advance(MainMenu.IdleTicks * 2);
        Assert.Equal(MainMenuPhase.Host, menu.Phase);   // it waits for the game, and then for its key
        menu.Hosting = new HostScreen(24642, null, new[] { "192.168.1.5" }, upnp: false);
        Assert.True(menu.TakesKeys);
        Assert.Equal("Hosting on port 24642. / Friends on your network join with / 192.168.1.5:24642 / "
                     + HostScreen.UpnpText(24642, UpnpState.Off, null) + " / " + HostScreen.PlayLine, menu.Describe());
        Assert.Equal(MainMenuPress.None, menu.Press(MenuKey.Down));   // a popup's keys: Select or Cancel
        menu.Advance(MainMenu.IdleTicks * 2);
        Assert.Equal(MainMenuPhase.Host, menu.Phase);
        Assert.Equal(MainMenuPress.Closed, menu.Press(MenuKey.Select));
        Assert.Equal(MainMenuPhase.Done, menu.Phase);
        Assert.Equal(MainMenuOutcome.HostNewGame, menu.Outcome);
    }

    [Fact]
    public void TheHostScreensCancelClosesItTooAndAnyOtherKeyDoesNothing()
    {
        var menu = AtMenu();
        menu.Press(MenuKey.Select);
        menu.Press(MenuKey.Select);
        menu.Advance(MainMenu.FadeTicks);
        menu.Hosting = new HostScreen(5000, null, Array.Empty<string>(), upnp: true);
        foreach (var k in new[] { MenuKey.Up, MenuKey.Down, MenuKey.Left, MenuKey.Right, MenuKey.PageUp, MenuKey.PageDown })
            Assert.Equal(MainMenuPress.None, menu.Press(k));
        Assert.Equal(MainMenuPress.None, menu.Press(null));
        Assert.Equal(MainMenuPress.Closed, menu.Press(MenuKey.Cancel));
        Assert.Equal((MainMenuPhase.Done, MainMenuOutcome.HostNewGame), (menu.Phase, menu.Outcome));
    }

    [Fact]
    public void LoadGameFadesToTheLoadScreenWhoseCancelComesBackToTheMenuOnNewGame()
    {
        var menu = AtMenu();
        menu.Press(MenuKey.Down);
        Assert.Equal(MainMenuPress.Chosen, menu.Press(MenuKey.Select));
        Assert.Equal((MainMenuPhase.Leaving, MainMenuOutcome.Load), (menu.Phase, menu.Outcome));
        menu.Advance(MainMenu.FadeTicks);
        Assert.Equal(MainMenuPhase.Load, menu.Phase);
        Assert.False(menu.TakesKeys || menu.ShowsMenu);   // the Load screen has the keys
        menu.Advance(MainMenu.IdleTicks * 2);
        Assert.Equal(MainMenuPhase.Load, menu.Phase);   // no idle timeout under it
        menu.LoadClosed();
        Assert.Equal((MainMenuPhase.Black, MainMenuOutcome.None), (menu.Phase, menu.Outcome));
        ToMenu(menu);
        Assert.Equal(MainMenuItem.NewGame, menu.Selected);   // GameOptions' CHECK_ABORT: TryStartGame's fresh menu state
        // A load chosen: the game starts.
        menu.Press(MenuKey.Down);
        menu.Press(MenuKey.Select);
        menu.Advance(MainMenu.FadeTicks);
        menu.LoadChosen();
        // The save picked is hosted under the host screen (stage 6a item 6).
        Assert.Equal((MainMenuPhase.Host, MainMenuOutcome.Load), (menu.Phase, menu.Outcome));
        menu.Hosting = new HostScreen(24642, null, Array.Empty<string>(), upnp: false);
        menu.Press(MenuKey.Select);
        Assert.Equal((MainMenuPhase.Done, MainMenuOutcome.Load), (menu.Phase, menu.Outcome));
    }

    // ------------------------------------------------------------ the join screen (stage 6a item 6)

    private static MainMenu AtJoin(string address = "", string port = "24642", string name = "Me")
    {
        var menu = AtMenu();
        menu.JoinLines = (address, port, name);
        menu.Press(MenuKey.Select);
        menu.Press(MenuKey.Right);
        Assert.Equal(MainMenuPress.Opened, menu.Press(MenuKey.Select));
        Assert.Equal(MainMenuBox.Join, menu.Box);
        return menu;
    }

    // Review round 1: a name longer than the buffer, its line untouched, is kept whole for the next opening.
    [Fact]
    public void ALongNameUntouchedIsKeptWholeWhenTheJoinScreenCloses()
    {
        string longName = new string('n', 60);
        var menu = AtJoin("10.0.0.2", "5000", longName);
        Assert.Equal(new string('n', 48), menu.Join!.Name);
        Assert.Equal(JoinPress.Leave, menu.PressJoin(TextKey.Cancel));
        Assert.Equal(("10.0.0.2", "5000", longName), menu.JoinLines);
    }

    [Fact]
    public void TheJoinScreenStartsFromTheLinesLastTypedAndKeepsThemWhenItCloses()
    {
        var menu = AtJoin("10.0.0.2", "5000", "Ann");
        var join = menu.Join!;
        Assert.Equal(("10.0.0.2", "5000", "Ann"), (join.Address, join.PortText, join.Name));
        menu.PressJoin(TextKey.Select);   // typing in Host
        menu.PressJoin(null, "7");
        menu.PressJoin(TextKey.Select);
        Assert.Equal("10.0.0.27", join.Address);
        Assert.Equal(JoinPress.Leave, menu.PressJoin(TextKey.Cancel));
        Assert.Equal(MainMenuBox.None, menu.Box);
        Assert.Equal(("10.0.0.27", "5000", "Ann"), menu.JoinLines);
        // Opened again: the lines as left.
        menu.Press(MenuKey.Select);
        menu.Press(MenuKey.Right);
        menu.Press(MenuKey.Select);
        Assert.Equal("10.0.0.27", menu.Join!.Address);
        Assert.Equal(JoinWidget.Host, menu.Join.Focus);   // the focus on the first line again
    }

    [Fact]
    public void TheJoinScreensConnectWaitsForTheHostsAnswerWelcomedTheMenuIsDoneAtOnce()
    {
        var menu = AtJoin("127.0.0.1");
        menu.PressJoin(TextKey.Down);
        menu.PressJoin(TextKey.Down);
        menu.PressJoin(TextKey.Down);
        Assert.Equal(JoinWidget.Connect, menu.Join!.Focus);
        Assert.False(menu.JoinAccepted());   // not before Connect
        Assert.Equal(MainMenuPress.Chosen, menu.Press(MenuKey.Select));
        Assert.True(menu.Join.Connecting);
        Assert.Equal(new JoinTarget("127.0.0.1", 24642, "Me"), menu.Join.Target);
        Assert.Equal($"Connecting to 127.0.0.1:24642... {JoinScreen.CancelHint}", menu.Describe());
        Assert.Equal(MainMenuPress.None, menu.Press(MenuKey.Select));   // only Cancel while it connects
        menu.Advance(MainMenu.IdleTicks * 2);
        Assert.Equal(MainMenuPhase.Menu, menu.Phase);   // the box holds the idle count
        Assert.True(menu.JoinAccepted());
        Assert.Equal((MainMenuPhase.Done, MainMenuOutcome.Join, MainMenuBox.None), (menu.Phase, menu.Outcome, menu.Box));
        Assert.Equal(("127.0.0.1", "24642", "Me"), menu.JoinLines);
        Assert.False(menu.JoinAccepted());
    }

    [Fact]
    public void ARefusalIsSaidOnTheJoinScreenAndItsSelectGoesBackToTheMenu()
    {
        var menu = AtJoin("127.0.0.1");
        Assert.False(menu.JoinFailed("too soon"));   // only while it connects
        for (int i = 0; i < 3; ++i)
            menu.PressJoin(TextKey.Up);   // wrapping: Cancel, Connect... up from Host
        Assert.Equal(JoinWidget.Name, menu.Join!.Focus);
        menu.PressJoin(TextKey.Down);
        Assert.Equal(JoinPress.Connect, menu.PressJoin(TextKey.Select));
        Assert.True(menu.JoinFailed("The game is full (4 players)."));
        Assert.Equal((JoinState.Refused, "The game is full (4 players)."), (menu.Join.State, menu.Join.Message));
        Assert.Equal("The game is full (4 players).", menu.Describe());
        Assert.False(menu.JoinAccepted());   // a welcome after a refusal joins nothing
        Assert.Equal(MainMenuPress.None, menu.Press(MenuKey.Down));
        Assert.Equal(MainMenuPress.Closed, menu.Press(MenuKey.Select));
        Assert.Equal((MainMenuPhase.Menu, MainMenuBox.None, MainMenuItem.NewGame), (menu.Phase, menu.Box, menu.Selected));
        Assert.Equal("> New Game <  Load Game  Super Melee  Setup  Quit", menu.Describe());
        // The idle count starts again as the screen closes.
        Assert.Equal(0, menu.IdleTicksCounted);
    }

    [Fact]
    public void CancelWhileConnectingGivesItUpBackOnTheJoinScreensLines()
    {
        var menu = AtJoin("127.0.0.1");
        menu.PressJoin(TextKey.Up);
        menu.PressJoin(TextKey.Up);
        Assert.Equal(JoinPress.Connect, menu.PressJoin(TextKey.Select));
        Assert.Equal(JoinPress.GaveUp, menu.PressJoin(TextKey.Cancel));
        Assert.Equal((MainMenuBox.Join, JoinState.Lines, JoinWidget.Connect), (menu.Box, menu.Join!.State, menu.Join.Focus));
        Assert.False(menu.JoinFailed("late"));   // the game given up: nothing to say
    }

    [Fact]
    public void SuperMeleeFadesOutToTheHostScreenAndItsEndComesBackOverItsLastPictureToItsEntry()
    {
        var menu = AtMenu();
        menu.Press(MenuKey.Down);
        menu.Press(MenuKey.Down);
        Assert.Equal(MainMenuPress.Chosen, menu.Press(MenuKey.Select));
        Assert.Equal((MainMenuPhase.Leaving, MainMenuOutcome.Melee, MainMenuBox.None), (menu.Phase, menu.Outcome, menu.Box));
        menu.Advance(MainMenu.FadeTicks);
        Assert.Equal((MainMenuPhase.Host, 1.0), (menu.Phase, menu.Black));
        Assert.Equal(MainMenuPress.None, menu.Press(MenuKey.Select));   // no melee under it yet
        menu.Hosting = new HostScreen(24642, null, new[] { "192.168.1.5" }, upnp: false);
        Assert.Equal("Hosting on port 24642. / Friends on your network join with / 192.168.1.5:24642 / UPnP is off: forward the port by hand if friends on the internet can't connect. / Press Enter to play.", menu.Describe());
        Assert.Equal(MainMenuPress.Closed, menu.Press(MenuKey.Select));
        Assert.Equal((MainMenuPhase.Done, MainMenuOutcome.Melee), (menu.Phase, menu.Outcome));

        menu = MainMenu.AfterMelee();
        Assert.Equal((MainMenuPhase.Black, MainMenuItem.SuperMelee, 0.0, true), (menu.Phase, menu.Selected, menu.Black, menu.OverMelee));
        menu.Advance(MainMenu.FadeTicks / 2);
        Assert.Equal(0.5, menu.Black, 3);
        menu.Advance(MainMenu.FadeTicks / 2);
        Assert.Equal((MainMenuPhase.MenuIn, 1.0, false), (menu.Phase, menu.Black, menu.OverMelee));
        ToMenu(menu);
        Assert.Equal((MainMenuItem.SuperMelee, MainMenuBox.None), (menu.Selected, menu.Box));
        menu = MainMenu.AfterMelee("The melee's setup couldn't be saved: no room");
        ToMenu(menu);
        Assert.Equal((MainMenuItem.SuperMelee, "The melee's setup couldn't be saved: no room"), (menu.Selected, menu.PopupText));
        // The idle round after one, its black an ordinary one.
        menu.Press(MenuKey.Select);
        menu.Advance(MainMenu.IdleTicks + 1 + MainMenu.IdleMusicTicks + MainMenu.FadeTicks + MainMenu.TitleTicks + MainMenu.FadeTicks);
        Assert.Equal(MainMenuPhase.Credits, menu.Phase);
        menu.CreditsOver();
        Assert.Equal((MainMenuPhase.Black, MainMenuItem.NewGame, 1.0, false), (menu.Phase, menu.Selected, menu.Black, menu.OverMelee));
    }

    [Fact]
    public void QuitFadesOutAskingNothing()
    {
        var menu = AtMenu();
        menu.Press(MenuKey.Down);
        menu.Press(MenuKey.Down);
        menu.Press(MenuKey.Down);
        menu.Press(MenuKey.Down);
        Assert.Equal(MainMenuPress.Chosen, menu.Press(MenuKey.Select));
        Assert.Equal((MainMenuPhase.Leaving, MainMenuOutcome.Quit), (menu.Phase, menu.Outcome));
        menu.Advance(MainMenu.FadeTicks / 2);
        Assert.Equal(0.5, menu.Black, 3);   // FadeAllToBlack over half a second
        menu.Advance(MainMenu.FadeTicks / 2);
        Assert.Equal((MainMenuPhase.Done, MainMenuOutcome.Quit), (menu.Phase, menu.Outcome));
    }

    [Fact]
    public void AGamesEndComesBackThroughTheBlackToTheMenuSayingWhy()
    {
        var plain = MainMenu.AfterGame();
        Assert.Equal((MainMenuPhase.Black, MainMenuBox.None), (plain.Phase, plain.Box));
        ToMenu(plain);
        Assert.Equal(MainMenuItem.NewGame, plain.Selected);
        var told = MainMenu.AfterGame("The host closed the game.");
        Assert.Equal((MainMenuBox.Popup, "The host closed the game."), (told.Box, told.PopupText));
        Assert.Equal(MainMenuPress.None, told.Press(MenuKey.Select));   // not while the black and the fade last
        ToMenu(told);
        Assert.Equal("The host closed the game.", told.Describe());
        told.Advance(MainMenu.IdleTicks * 2);
        Assert.Equal(MainMenuPhase.Menu, told.Phase);   // the popup holds the idle count
        Assert.Equal(MainMenuPress.Closed, told.Press(MenuKey.Select));
        Assert.Equal("> New Game <  Load Game  Super Melee  Setup  Quit", told.Describe());
    }

    // ------------------------------------------------------------ Setup (stage 6a item 7)

    private static MainMenu AtSetup(ClientSettings? settings = null)
    {
        var menu = AtMenu();
        menu.NewSetup = () => new SetupScreen(settings ?? new ClientSettings(), "sys");
        menu.Press(MenuKey.Up);
        menu.Press(MenuKey.Up);
        Assert.Equal(MainMenuItem.Setup, menu.Selected);
        Assert.Equal(MainMenuPress.Opened, menu.Press(MenuKey.Select));
        return menu;
    }

    [Fact]
    public void SetupOpensOverTheMenuWithNoFadeHoldingTheIdleCountAndItsQuitComesBackOnSetup()
    {
        var opened = new ClientSettings { WindowScale = 150 };
        var menu = AtSetup(opened);
        Assert.Equal((MainMenuPhase.Menu, MainMenuBox.Setup), (menu.Phase, menu.Box));   // restart.c's SETUP_GAME: no fade
        Assert.Same(opened, menu.Setup!.Opened);
        Assert.Equal((SetupPage.Main, SetupLine.Display), (menu.Setup.Page, menu.Setup.Focus));
        Assert.StartsWith("Setup: > Display <", menu.Describe());
        menu.Advance(MainMenu.IdleTicks * 2);
        Assert.Equal((MainMenuPhase.Menu, MainMenuBox.Setup), (menu.Phase, menu.Box));   // Setup is its own loop: no idle timeout
        // The menu keys go to it (Up on its first line wraps to Quit Setup), the text keys too; nothing to the menu's cursor.
        Assert.Equal(MainMenuPress.Moved, menu.Press(MenuKey.Up));
        Assert.Equal((SetupLine.Quit, MainMenuItem.Setup), (menu.Setup.Focus, menu.Selected));
        Assert.Equal(SetupPress.Changed, menu.PressSetup(TextKey.Down));
        Assert.Equal(SetupLine.Display, menu.Setup.Focus);
        var setup = menu.Setup;
        // Quit Setup (Cancel on the first page goes to it and selects it): closed, back on Setup, the idle count set again.
        Assert.Equal(SetupPress.Leave, menu.PressSetup(TextKey.Cancel));
        Assert.Equal((MainMenuBox.None, (SetupScreen?)null, MainMenuItem.Setup), (menu.Box, menu.Setup, menu.Selected));
        Assert.Equal(0, menu.IdleTicksCounted);
        Assert.Equal(SetupLine.Quit, setup.Focus);
        Assert.Equal(SetupPress.None, menu.PressSetup(TextKey.Select));   // nothing once it's closed
        Assert.Equal(SetupPress.None, menu.BindSetup("W"));
        // Opened again: a fresh Setup from the client's settings as they stand.
        Assert.Equal(MainMenuPress.Opened, menu.Press(MenuKey.Select));
        Assert.NotSame(setup, menu.Setup);
    }

    [Fact]
    public void SetupsQuitThroughTheMenusPressClosesItAndAControlsKeyIsBoundThroughTheMenu()
    {
        var menu = AtSetup();
        menu.PressSetup(TextKey.Down);
        menu.PressSetup(TextKey.Down);   // Controls
        menu.PressSetup(TextKey.Select);
        Assert.Equal((SetupPage.Controls, SetupLine.Thrust), (menu.Setup!.Page, menu.Setup.Focus));
        menu.PressSetup(TextKey.Select);
        Assert.Equal(SetupState.Binding, menu.Setup.State);
        Assert.Equal(SetupPress.Changed, menu.BindSetup("W"));
        Assert.Equal(new[] { "W" }, menu.Setup.Settings.Keys[FlightControl.Thrust]);
        var setup = menu.Setup;
        Assert.Equal(MainMenuPress.Moved, menu.Press(MenuKey.Cancel));   // the page's Done: back to the first page
        Assert.Equal(SetupPage.Main, setup.Page);
        Assert.Equal(MainMenuPress.Closed, menu.Press(MenuKey.Cancel));   // Quit Setup
        Assert.Equal(MainMenuBox.None, menu.Box);
        Assert.True(setup.Changed);
    }

    [Fact]
    public void TheStartsMessageShowsOnceTheMenuIsUpAndTellSaysOneOverTheBareMenu()
    {
        var menu = MainMenu.AtStart("The settings couldn't be read.");
        Assert.Equal(MainMenuPhase.Title, menu.Phase);
        Assert.Equal(MainMenuPress.Closed, menu.Press(null));   // the title takes its key as ever
        ToMenu(menu);
        Assert.Equal((MainMenuBox.Popup, "The settings couldn't be read."), (menu.Box, menu.PopupText));
        menu.Press(MenuKey.Select);
        Assert.Equal(MainMenuBox.None, menu.Box);
        menu.Tell("Not saved.");
        Assert.Equal((MainMenuBox.Popup, "Not saved."), (menu.Box, menu.PopupText));
        menu.Tell("Another.");
        Assert.Equal("Not saved.", menu.PopupText);   // not over a box
    }

    // ------------------------------------------------------------ --menu-script

    [Fact]
    public void TheMenuScriptIsMenuKeysAnyKeyAndWaits()
    {
        var s = MainMenuScript.Parse("key, select,down,up,left,right,cancel,wait:30");
        Assert.Equal(new MainMenuScript.Step[]
        {
            new(null, Any: true), new(MenuKey.Select, Edit: TextKey.Select), new(MenuKey.Down, Edit: TextKey.Down),
            new(MenuKey.Up, Edit: TextKey.Up), new(MenuKey.Left, Edit: TextKey.Left), new(MenuKey.Right, Edit: TextKey.Right),
            new(MenuKey.Cancel, Edit: TextKey.Cancel), new(null, Frames: 30),
        }, s.Steps);
        // The join screen's (stage 6a item 6): its text entries' keys, and characters typed one a step.
        Assert.Equal(new MainMenuScript.Step[]
        {
            new(null, Edit: TextKey.PageUp), new(null, Edit: TextKey.PageDown), new(null, Edit: TextKey.Home),
            new(null, Edit: TextKey.End), new(null, Edit: TextKey.Delete), new(null, Edit: TextKey.Backspace),
            new(null, Typed: "["), new(null, Typed: ":"), new(null, Typed: " "), new(null, Typed: "1"), new(null, Typed: "]"),
        }, MainMenuScript.Parse("pageup,pagedown,home,end,delete,backspace, type:[: 1]").Steps);
        Assert.Throws<ArgumentException>(() => MainMenuScript.Parse("type:"));
        // Setup's (stage 6a item 7): the key a control's slot waits for, by name.
        Assert.Equal(new MainMenuScript.Step[] { new(null, Bind: "W"), new(null, Bind: "Kp 8") }, MainMenuScript.Parse("bind:W, bind:Kp 8").Steps);
        Assert.Throws<ArgumentException>(() => MainMenuScript.Parse("bind:"));
        Assert.Empty(MainMenuScript.Parse("").Steps);
        Assert.Throws<ArgumentException>(() => MainMenuScript.Parse("select,jump"));
        Assert.Throws<ArgumentException>(() => MainMenuScript.Parse("wait:0"));
        Assert.Throws<ArgumentException>(() => MainMenuScript.Parse("wait:-3"));
        Assert.Throws<ArgumentException>(() => MainMenuScript.Parse("wait:x"));
    }
}
