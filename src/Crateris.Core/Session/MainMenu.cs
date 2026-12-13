// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (restart.c DoRestart, RestartMenu,
// TryStartGame and StartGame; fmv.c SplashScreen; confirm.c DoPopupWindow;
// gameopt.c GameOptions' load from the main menu), Copyright Paul Reiche,
// Fred Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Systems;

namespace Crateris.Core.Session;

/// <summary>The main menu's entries, as UQM's picture paints them (restart.c's START_NEW_GAME .. QUIT_GAME).</summary>
public enum MainMenuItem { NewGame, LoadGame, SuperMelee, Setup, Quit }

/// <summary>Where the program's flow is between games (<see cref="MainMenu"/>).</summary>
public enum MainMenuPhase
{
    /// <summary>The title (graphics.title): 3 s or a key, its first half second fading in (SplashScreen).</summary>
    Title,
    /// <summary>The title fading to black (half a second).</summary>
    TitleOut,
    /// <summary>Black for half a second (RestartMenu's fade to black, the screen already black).</summary>
    Black,
    /// <summary>The menu fading in (half a second): DoRestart's first pass, taking no keys.</summary>
    MenuIn,
    /// <summary>The menu, taking its keys; the idle time counting while no box is over it.</summary>
    Menu,
    /// <summary>Idle: the music's fade (a second), the menu still up, taking no keys.</summary>
    IdleWait,
    /// <summary>Idle: the menu fading to black (half a second) before the title and the credits.</summary>
    IdleOut,
    /// <summary>The idle credits (<c>Credits (FALSE)</c>), which the client runs; <see cref="MainMenu.CreditsOver"/> ends them.</summary>
    Credits,
    /// <summary>The menu fading to black (half a second) before what was chosen.</summary>
    Leaving,
    /// <summary>The Load screen (the client's): <see cref="MainMenu.LoadClosed"/> or <see cref="MainMenu.LoadChosen"/> ends it.</summary>
    Load,
    /// <summary>Gone to what was chosen (<see cref="MainMenu.Outcome"/>).</summary>
    Done,
}

/// <summary>What the main menu leads to once <see cref="MainMenuPhase.Done"/>.</summary>
public enum MainMenuOutcome
{
    None,
    /// <summary>New Game, host: a new game hosted, with the intro.</summary>
    HostNewGame,
    /// <summary>Load Game: a save picked on the Load screen, hosted.</summary>
    Load,
    /// <summary>Quit: the program ends.</summary>
    Quit,
}

/// <summary>A box over the menu.</summary>
public enum MainMenuBox
{
    None,
    /// <summary>New Game's choice: host a new game, or join a friend's.</summary>
    NewGame,
    /// <summary>A message (DoPopupWindow): Select or Cancel closes it.</summary>
    Popup,
}

/// <summary>What a key did on the main menu.</summary>
public enum MainMenuPress { None, Moved, Opened, Closed, Chosen }

/// <summary>
/// The main menu and the program's flow between games (stage 6a item 5,
/// the stage 6 plan's rule 7), without drawing, on UQM's clock of ticks
/// (840 a second). The program starts at the title (SplashScreen: 3 s or
/// any key, its first half second fading in, then half a second fading
/// out), then RestartMenu's half second of black and the menu fading in
/// over half a second; a game ending comes back to the black and the menu
/// (<see cref="AfterGame"/>), with a message if the game ended for a reason
/// to say ("The host closed the game."). The menu (DoRestart): the five
/// entries UQM's picture paints, the cursor on New Game; Up and Down move
/// it round the five; Left and Right move nothing but count as input; 20 s
/// with no input (no box up: UQM 0.8.0's, <c>music.mainmenu</c> being in
/// no package) waits the music's second, fades to black and plays the
/// title and the idle credits, <c>Credits (FALSE)</c>, then the menu again,
/// the cursor back on New Game (TryStartGame's fresh menu state). Select:
/// New Game asks host or join (the port's choice box, the picture having
/// no room for a sixth word); host fades out to a new game; join comes
/// later (item 6), as do Super Melee (6d) and Setup (item 7), each said
/// in a popup (DoPopupWindow: Select or Cancel closes it); Load Game fades
/// out to the Load screen, whose cancel comes back to the menu with the
/// cursor on New Game (GameOptions' CHECK_ABORT, a fresh menu state);
/// Quit fades out and ends the program, asking nothing.
/// </summary>
public sealed class MainMenu
{
    /// <summary>ONE_SECOND: the clock's ticks a second.</summary>
    public const int OneSecond = 840;

    /// <summary>The fades' and RestartMenu's black's length (ONE_SECOND / 2).</summary>
    public const int FadeTicks = OneSecond / 2;

    /// <summary>The title's wait for a key (SplashScreen's WaitForAnyButton, 3 s).</summary>
    public const int TitleTicks = OneSecond * 3;

    /// <summary>The idle timeout (InactTimeOut: 20 s, the main menu's music not loading).</summary>
    public const int IdleTicks = OneSecond * 20;

    /// <summary>The music's fade as the idle timeout comes (FadeMusic (0, ONE_SECOND)).</summary>
    public const int IdleMusicTicks = OneSecond;

    /// <summary>The entries, in order.</summary>
    public static readonly IReadOnlyList<MainMenuItem> Items =
        new[] { MainMenuItem.NewGame, MainMenuItem.LoadGame, MainMenuItem.SuperMelee, MainMenuItem.Setup, MainMenuItem.Quit };

    /// <summary>The popups for the entries that come later.</summary>
    public const string JoinLater = "Joining a friend's game comes in a later stage.",
        MeleeLater = "Super Melee comes in a later stage.",
        SetupLater = "Setup comes in a later stage.";

    /// <summary>New Game's choice box: its question and its two answers.</summary>
    public const string ChoiceQuestion = "Host or join?", ChoiceHost = "Host", ChoiceJoin = "Join";

    private long _t;          // ticks into the phase
    private long _idle;       // ticks since the last input (LastInputTime)
    private bool _idleRound;  // the title is the idle timeout's, the credits after it

    private MainMenu(MainMenuPhase phase, string? message)
    {
        Phase = phase;
        if (message is not null)
            (Box, PopupText) = (MainMenuBox.Popup, message);
    }

    /// <summary>The program's start: the title, then the menu.</summary>
    public static MainMenu AtStart() => new(MainMenuPhase.Title, null);

    /// <summary>A game over (lost, won, quit, the host gone, refused): the black, then the menu, saying <paramref name="message"/> if given.</summary>
    public static MainMenu AfterGame(string? message = null) => new(MainMenuPhase.Black, message);

    public MainMenuPhase Phase { get; private set; }

    /// <summary>The entry lit (the cursor).</summary>
    public MainMenuItem Selected { get; private set; } = MainMenuItem.NewGame;

    /// <summary>The box over the menu.</summary>
    public MainMenuBox Box { get; private set; }

    /// <summary>On New Game's choice box: whether Join is lit (Host as it opens).</summary>
    public bool JoinLit { get; private set; }

    /// <summary>The popup's message (with <see cref="MainMenuBox.Popup"/>).</summary>
    public string? PopupText { get; private set; }

    /// <summary>What was chosen, once <see cref="MainMenuPhase.Done"/>.</summary>
    public MainMenuOutcome Outcome { get; private set; }

    /// <summary>The ticks with no input on the menu (the idle timeout's count).</summary>
    public long IdleTicksCounted => _idle;

    /// <summary>Whether the title shown is the idle timeout's (the credits after it).</summary>
    public bool IdleRound => _idleRound;

    /// <summary>Whether the menu's picture is up (fading in, taking keys, idling or fading out).</summary>
    public bool ShowsMenu => Phase is MainMenuPhase.MenuIn or MainMenuPhase.Menu or MainMenuPhase.IdleWait
        or MainMenuPhase.IdleOut or MainMenuPhase.Leaving;

    /// <summary>Whether the title's picture is up.</summary>
    public bool ShowsTitle => Phase is MainMenuPhase.Title or MainMenuPhase.TitleOut;

    /// <summary>Whether a key does something now: the title, or the menu (and its box) faded in.</summary>
    public bool TakesKeys => Phase is MainMenuPhase.Title or MainMenuPhase.Menu;

    /// <summary>How black the screen is over the picture: 0 none, 1 black (the fades).</summary>
    public double Black => Phase switch
    {
        MainMenuPhase.Title => 1 - Math.Min(1.0, (double)_t / FadeTicks),
        MainMenuPhase.TitleOut or MainMenuPhase.IdleOut or MainMenuPhase.Leaving => Math.Min(1.0, (double)_t / FadeTicks),
        MainMenuPhase.MenuIn => 1 - Math.Min(1.0, (double)_t / FadeTicks),
        MainMenuPhase.Menu or MainMenuPhase.IdleWait => 0,
        _ => 1,
    };

    /// <summary>The time passing: the fades, the title's wait and the idle timeout, a phase's end going on into the next.</summary>
    public void Advance(long ticks)
    {
        while (ticks > 0)
        {
            long left = TicksLeft();
            long step = Math.Min(ticks, left);
            _t += step;
            // The idle time counts from DoRestart's first pass (the fade in) and only on the bare menu: a box (UQM's
            // popup, the port's choice) holds DoRestart in its own loop, and its closing counts as input.
            if (Phase == MainMenuPhase.MenuIn || (Phase == MainMenuPhase.Menu && Box == MainMenuBox.None))
                _idle += step;
            ticks -= step;
            if (step < left)
                return;
            Next();
        }
    }

    // The ticks until the phase ends by itself (long.MaxValue: it waits for the client or a key).
    private long TicksLeft() => Phase switch
    {
        MainMenuPhase.Title => TitleTicks - _t,
        MainMenuPhase.TitleOut or MainMenuPhase.Black or MainMenuPhase.MenuIn or MainMenuPhase.IdleOut
            or MainMenuPhase.Leaving => FadeTicks - _t,
        // GetTimeCounter () - LastInputTime > InactTimeOut: a tick past the 20 s.
        MainMenuPhase.Menu when Box == MainMenuBox.None => IdleTicks + 1 - _idle,
        MainMenuPhase.IdleWait => IdleMusicTicks - _t,
        _ => long.MaxValue,
    };

    private void Next()
    {
        switch (Phase)
        {
            case MainMenuPhase.Title:
                Enter(MainMenuPhase.TitleOut);
                break;
            case MainMenuPhase.TitleOut:
                Enter(_idleRound ? MainMenuPhase.Credits : MainMenuPhase.Black);
                break;
            case MainMenuPhase.Black:
                Enter(MainMenuPhase.MenuIn);
                _idle = 0;   // DoRestart's first pass sets LastInputTime as the fade in starts
                break;
            case MainMenuPhase.MenuIn:
                Enter(MainMenuPhase.Menu);
                break;
            case MainMenuPhase.Menu:
                Enter(MainMenuPhase.IdleWait);
                break;
            case MainMenuPhase.IdleWait:
                Enter(MainMenuPhase.IdleOut);
                break;
            case MainMenuPhase.IdleOut:
                _idleRound = true;
                Enter(MainMenuPhase.Title);
                break;
            case MainMenuPhase.Leaving:
                Enter(Outcome == MainMenuOutcome.Load ? MainMenuPhase.Load : MainMenuPhase.Done);
                break;
        }
    }

    private void Enter(MainMenuPhase phase)
    {
        Phase = phase;
        _t = 0;
    }

    /// <summary>
    /// A key: a menu key, or null for any other key (only the title takes
    /// one: WaitForAnyButton). Nothing while the screen fades.
    /// </summary>
    public MainMenuPress Press(MenuKey? key)
    {
        if (Phase == MainMenuPhase.Title)
        {
            Enter(MainMenuPhase.TitleOut);
            return MainMenuPress.Closed;
        }
        if (Phase != MainMenuPhase.Menu || key is not MenuKey k)
            return MainMenuPress.None;
        switch (Box)
        {
            case MainMenuBox.Popup:
                // DoPopup: Select or Cancel closes it; RestartMenu's LastInputTime is set again after it.
                if (k is not (MenuKey.Select or MenuKey.Cancel))
                    return MainMenuPress.None;
                Close();
                return MainMenuPress.Closed;
            case MainMenuBox.NewGame:
                switch (k)
                {
                    case MenuKey.Cancel:
                        Close();
                        return MainMenuPress.Closed;
                    case MenuKey.Select when JoinLit:
                        Popup(JoinLater);
                        return MainMenuPress.Opened;
                    case MenuKey.Select:
                        Box = MainMenuBox.None;
                        Leave(MainMenuOutcome.HostNewGame);
                        return MainMenuPress.Chosen;
                    case MenuKey.Left or MenuKey.Right or MenuKey.Up or MenuKey.Down:
                        JoinLit = !JoinLit;
                        return MainMenuPress.Moved;
                }
                return MainMenuPress.None;
        }
        switch (k)
        {
            case MenuKey.Up:
                Selected = (MainMenuItem)(((int)Selected + Items.Count - 1) % Items.Count);
                _idle = 0;
                return MainMenuPress.Moved;
            case MenuKey.Down:
                Selected = (MainMenuItem)(((int)Selected + 1) % Items.Count);
                _idle = 0;
                return MainMenuPress.Moved;
            case MenuKey.Left:
            case MenuKey.Right:
                _idle = 0;   // does nothing, but counts as input for the timeout
                return MainMenuPress.None;
            case MenuKey.Select:
                switch (Selected)
                {
                    case MainMenuItem.NewGame:
                        (Box, JoinLit) = (MainMenuBox.NewGame, false);
                        return MainMenuPress.Opened;
                    case MainMenuItem.LoadGame:
                        Leave(MainMenuOutcome.Load);
                        return MainMenuPress.Chosen;
                    case MainMenuItem.SuperMelee:
                        Popup(MeleeLater);
                        return MainMenuPress.Opened;
                    case MainMenuItem.Setup:
                        Popup(SetupLater);
                        return MainMenuPress.Opened;
                    default:
                        Leave(MainMenuOutcome.Quit);
                        return MainMenuPress.Chosen;
                }
        }
        return MainMenuPress.None;   // Cancel and the page keys: DoRestart has none
    }

    private void Popup(string text) => (Box, PopupText) = (MainMenuBox.Popup, text);

    private void Close()
    {
        (Box, PopupText, JoinLit) = (MainMenuBox.None, null, false);
        _idle = 0;
    }

    private void Leave(MainMenuOutcome outcome)
    {
        Outcome = outcome;
        Enter(MainMenuPhase.Leaving);
    }

    /// <summary>The idle credits are over (a key, their time-out, or given up): the black, then the menu, the cursor on New Game.</summary>
    public void CreditsOver()
    {
        if (Phase != MainMenuPhase.Credits)
            return;
        Fresh();
    }

    /// <summary>The Load screen left with no load (its cancel): the black, then the menu, the cursor on New Game.</summary>
    public void LoadClosed()
    {
        if (Phase != MainMenuPhase.Load)
            return;
        Outcome = MainMenuOutcome.None;
        Fresh();
    }

    /// <summary>A save picked on the Load screen loaded: the game starts.</summary>
    public void LoadChosen()
    {
        if (Phase == MainMenuPhase.Load)
            Enter(MainMenuPhase.Done);
    }

    // TryStartGame's fresh menu state: the cursor on New Game, no idle round, by RestartMenu's black.
    private void Fresh()
    {
        Selected = MainMenuItem.NewGame;
        _idleRound = false;
        (Box, PopupText, JoinLit) = (MainMenuBox.None, null, false);
        Enter(MainMenuPhase.Black);
    }

    /// <summary>An entry's name, for the log and the status lines.</summary>
    public static string Name(MainMenuItem item) => item switch
    {
        MainMenuItem.NewGame => "New Game",
        MainMenuItem.LoadGame => "Load Game",
        MainMenuItem.SuperMelee => "Super Melee",
        MainMenuItem.Setup => "Setup",
        _ => "Quit",
    };

    /// <summary>The menu as words, for the status lines and the log: the entries with the lit one marked, and the box.</summary>
    public string Describe()
    {
        string entries = string.Join("  ", Items.Select(i => i == Selected ? $"> {Name(i)} <" : Name(i)));
        return Box switch
        {
            MainMenuBox.NewGame => $"{ChoiceQuestion}   {(JoinLit ? ChoiceHost : $"> {ChoiceHost} <")}   {(JoinLit ? $"> {ChoiceJoin} <" : ChoiceJoin)}",
            MainMenuBox.Popup => PopupText ?? "",
            _ => entries,
        };
    }
}

/// <summary>
/// The main menu's testing entry (stage 6a item 5): --menu-script KEYS
/// gives the program's flow between games its keys, one a frame while it
/// takes keys (the title, the menu and its boxes, the idle credits once
/// they run), going on from where it was each time the flow comes back to
/// the menu: up, down, left, right, select, cancel (the menu keys), key
/// (any other key: the title takes it) and wait:N (N frames with no key),
/// separated by commas. The Load screen's keys are --save-screen-keys'.
/// </summary>
public sealed record MainMenuScript(IReadOnlyList<MainMenuScript.Step> Steps)
{
    /// <summary>A key (null Key: any other key), or a wait of Frames frames.</summary>
    public sealed record Step(MenuKey? Key, bool Any = false, int Frames = 0);

    public static MainMenuScript Parse(string text)
    {
        var steps = new List<Step>();
        foreach (var raw in text.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string part = raw.Trim();
            if (part.StartsWith("wait:", StringComparison.Ordinal))
            {
                if (!int.TryParse(part[5..], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture,
                        out int frames) || frames < 1)
                    throw new ArgumentException($"--menu-script's wait:N is a number of frames from 1, not \"{part}\"");
                steps.Add(new Step(null, Frames: frames));
                continue;
            }
            steps.Add(part switch
            {
                "up" => new Step(MenuKey.Up),
                "down" => new Step(MenuKey.Down),
                "left" => new Step(MenuKey.Left),
                "right" => new Step(MenuKey.Right),
                "select" => new Step(MenuKey.Select),
                "cancel" => new Step(MenuKey.Cancel),
                "key" => new Step(null, Any: true),
                _ => throw new ArgumentException($"--menu-script has no step \"{part}\" (up, down, left, right, select, cancel, key, wait:N)"),
            });
        }
        return new MainMenuScript(steps);
    }
}
