// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Session;
using Crateris.Core.Systems;

namespace Crateris.Core.Tests;

/// <summary>
/// The main menu and the program's flow between games (stage 6a item 5):
/// UQM's title (3 s or a key), RestartMenu's black and fade, DoRestart's
/// five entries with Up and Down wrapping, Left and Right counting as input,
/// the 20 s idle timeout to the title and Credits (FALSE) and back with the
/// cursor on New Game, each entry's outcome, New Game's choice (host or
/// join, cancel back), the popups (DoPopupWindow: Select or Cancel), Load
/// Game's screen and its cancel, a game's end back at the menu with its
/// message; and the --menu-script.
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
        boxed.Press(MenuKey.Down);
        boxed.Press(MenuKey.Down);
        boxed.Advance(MainMenu.IdleTicks - 100 - boxed.IdleTicksCounted);
        boxed.Press(MenuKey.Select);   // Super Melee's popup, 100 ticks short of the timeout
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
    public void NewGameAsksHostOrJoinHostLeadingToANewGameJoinComingLaterCancelBack()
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
        Assert.Equal(MainMenuPress.Opened, menu.Press(MenuKey.Select));
        Assert.Equal((MainMenuBox.Popup, MainMenu.JoinLater), (menu.Box, menu.PopupText));
        Assert.Equal(MainMenuPress.None, menu.Press(MenuKey.Down));   // DoPopup: only Select or Cancel
        Assert.Equal(MainMenuPress.Closed, menu.Press(MenuKey.Select));
        Assert.Equal((MainMenuBox.None, MainMenuItem.NewGame, MainMenuPhase.Menu), (menu.Box, menu.Selected, menu.Phase));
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
        Assert.Equal(MainMenuPhase.Done, menu.Phase);
        Assert.Equal(MainMenuOutcome.HostNewGame, menu.Outcome);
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
        Assert.Equal((MainMenuPhase.Done, MainMenuOutcome.Load), (menu.Phase, menu.Outcome));
    }

    [Fact]
    public void SuperMeleeAndSetupComeLaterInAPopupAndQuitFadesOutAskingNothing()
    {
        var menu = AtMenu();
        menu.Press(MenuKey.Down);
        menu.Press(MenuKey.Down);
        Assert.Equal(MainMenuPress.Opened, menu.Press(MenuKey.Select));
        Assert.Equal((MainMenuBox.Popup, MainMenu.MeleeLater), (menu.Box, menu.PopupText));
        Assert.Equal(MainMenuPress.Closed, menu.Press(MenuKey.Cancel));
        Assert.Equal(MainMenuItem.SuperMelee, menu.Selected);   // the cursor stays
        menu.Press(MenuKey.Down);
        menu.Press(MenuKey.Select);
        Assert.Equal((MainMenuBox.Popup, MainMenu.SetupLater), (menu.Box, menu.PopupText));
        Assert.Equal(MainMenu.SetupLater, menu.Describe());
        menu.Press(MenuKey.Select);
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

    // ------------------------------------------------------------ --menu-script

    [Fact]
    public void TheMenuScriptIsMenuKeysAnyKeyAndWaits()
    {
        var s = MainMenuScript.Parse("key, select,down,up,left,right,cancel,wait:30");
        Assert.Equal(new MainMenuScript.Step[]
        {
            new(null, Any: true), new(MenuKey.Select), new(MenuKey.Down), new(MenuKey.Up), new(MenuKey.Left), new(MenuKey.Right),
            new(MenuKey.Cancel), new(null, Frames: 30),
        }, s.Steps);
        Assert.Empty(MainMenuScript.Parse("").Steps);
        Assert.Throws<ArgumentException>(() => MainMenuScript.Parse("select,jump"));
        Assert.Throws<ArgumentException>(() => MainMenuScript.Parse("wait:0"));
        Assert.Throws<ArgumentException>(() => MainMenuScript.Parse("wait:-3"));
        Assert.Throws<ArgumentException>(() => MainMenuScript.Parse("wait:x"));
    }
}
