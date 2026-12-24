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

using Crateris.Core.Net;
using Crateris.Core.Systems;
using Crateris.Core.World;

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
    /// <summary>
    /// The host screen over black (stage 6a item 6): the game hosted (New
    /// Game's Host, the save picked on the Load screen, or Super Melee) has started under
    /// it, the client's to start as the phase comes and to give its
    /// <see cref="MainMenu.Hosting"/>; Select or Cancel closes it, and the game shows.
    /// </summary>
    Host,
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
    /// <summary>Super Melee: its setup screen, hosted (stage 6d item 7).</summary>
    Melee,
    /// <summary>New Game, join: the join screen's game, the host's welcome taken (stage 6a item 6).</summary>
    Join,
}

/// <summary>A box over the menu.</summary>
public enum MainMenuBox
{
    None,
    /// <summary>New Game's choice: host a new game, or join a friend's.</summary>
    NewGame,
    /// <summary>A message (DoPopupWindow): Select or Cancel closes it.</summary>
    Popup,
    /// <summary>The join screen (<see cref="MainMenu.Join"/>, stage 6a item 6).</summary>
    Join,
    /// <summary>Setup (<see cref="MainMenu.Setup"/>, stage 6a item 7).</summary>
    Setup,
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
/// no room for a sixth word); host fades out to a new game; join opens the
/// join screen over the menu (<see cref="JoinScreen"/>, item 6), whose
/// game, once the host welcomes it, takes over at once (no fade), and
/// whose refusal, said, or cancel comes back to the menu; Setup opens
/// Setup over the menu (<see cref="SetupScreen"/>, item 7: as UQM's, no
/// fade, the idle count held while it's up and set again as it closes, the
/// cursor kept on Setup); Super Melee fades out to its setup screen (stage
/// 6d item 7), whose leaving comes back to the menu with the cursor still on
/// it (<see cref="AfterMelee"/>); Load Game fades out to the Load screen,
/// whose cancel comes back to the menu with the cursor on New Game
/// (GameOptions' CHECK_ABORT, a fresh menu state); Quit fades out and ends
/// the program, asking nothing. A game hosted (New Game's Host, a save
/// picked on the Load screen, Super Melee) shows the host screen first, over black
/// (<see cref="MainMenuPhase.Host"/>, item 6).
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

    /// <summary>The program's start: the title, then the menu, saying <paramref name="message"/> if given (a bad settings file, stage 6a item 7).</summary>
    public static MainMenu AtStart(string? message = null) => new(MainMenuPhase.Title, message);

    /// <summary>A game over (lost, won, quit, the host gone, refused): the black, then the menu, saying <paramref name="message"/> if given.</summary>
    public static MainMenu AfterGame(string? message = null) => new(MainMenuPhase.Black, message);

    /// <summary>
    /// Super Melee left (Melee's return): its last picture fades to black,
    /// then the menu, the cursor still on Super Melee (UQM's menu state is
    /// kept), saying <paramref name="message"/> if given.
    /// </summary>
    public static MainMenu AfterMelee(string? message = null) =>
        new(MainMenuPhase.Black, message) { Selected = MainMenuItem.SuperMelee, _overMelee = true };

    private bool _overMelee;

    /// <summary>Whether the melee left still shows, fading out (<see cref="Black"/> over it).</summary>
    public bool OverMelee => _overMelee && Phase == MainMenuPhase.Black;

    public MainMenuPhase Phase { get; private set; }

    /// <summary>
    /// The menu's screen as the music sees it (stage 6c item 5,
    /// <see cref="Audio.MusicDirector.Show"/>): restart.c's
    /// <c>music.mainmenu</c> from DoRestart's first pass (the menu fading
    /// in) while the menu and its boxes are up, faded out over a second as
    /// its idle time runs out; the idle credits' own; silence on the title,
    /// the fades to black, and once the menu has gone: Load Game too, whose
    /// choice ends DoRestart, RestartMenu stopping the music (restart.c)
    /// before the Load screen opens (PickGame's fade and pause then act on
    /// nothing), its cancel starting the menu's music again from the top as
    /// the menu fades in.
    /// </summary>
    public Audio.MusicScene MusicScene => MusicSceneOf(Phase);

    /// <summary>The <see cref="MusicScene"/> in a phase.</summary>
    public static Audio.MusicScene MusicSceneOf(MainMenuPhase phase) => phase switch
    {
        MainMenuPhase.MenuIn or MainMenuPhase.Menu => new Audio.MusicScene(Audio.MusicPlace.MainMenu),
        MainMenuPhase.IdleWait => new Audio.MusicScene(Audio.MusicPlace.MainMenuFading),
        MainMenuPhase.Credits => new Audio.MusicScene(Audio.MusicPlace.Credits),
        _ => Audio.MusicScene.Silence,
    };

    /// <summary>The entry lit (the cursor).</summary>
    public MainMenuItem Selected { get; private set; } = MainMenuItem.NewGame;

    /// <summary>The box over the menu.</summary>
    public MainMenuBox Box { get; private set; }

    /// <summary>On New Game's choice box: whether Join is lit (Host as it opens).</summary>
    public bool JoinLit { get; private set; }

    /// <summary>The popup's message (with <see cref="MainMenuBox.Popup"/>).</summary>
    public string? PopupText { get; private set; }

    /// <summary>The join screen (with <see cref="MainMenuBox.Join"/>).</summary>
    public JoinScreen? Join { get; private set; }

    /// <summary>
    /// What the join screen's lines start with as it opens: the client's
    /// (the last typed in the program, the port, the player's name); kept
    /// up to date as the join screen closes or its game is welcomed.
    /// </summary>
    public (string Address, string Port, string Name) JoinLines { get; set; } = ("", Protocol.DefaultPort.ToString(), "");

    /// <summary>The joystick alphabet the join screen's text entries take (text.joyalpha), if the client has it.</summary>
    public JoystickAlphabet? Joystick { get; set; }

    /// <summary>Setup (with <see cref="MainMenuBox.Setup"/>).</summary>
    public SetupScreen? Setup { get; private set; }

    /// <summary>Makes Setup as the Setup entry opens it: the client's, with its settings as they stand (defaults without one).</summary>
    public Func<SetupScreen> NewSetup { get; set; } = () => new SetupScreen(new ClientSettings());

    /// <summary>The host screen (with <see cref="MainMenuPhase.Host"/>, once the client has started the game and given it).</summary>
    public HostScreen? Hosting { get; set; }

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

    /// <summary>Whether a key does something now: the title, the menu (and its box) faded in, or the host screen once it's given.</summary>
    public bool TakesKeys => Phase is MainMenuPhase.Title or MainMenuPhase.Menu || (Phase == MainMenuPhase.Host && Hosting is not null);

    /// <summary>How black the screen is over the picture: 0 none, 1 black (the fades).</summary>
    public double Black => Phase switch
    {
        MainMenuPhase.Title => 1 - Math.Min(1.0, (double)_t / FadeTicks),
        MainMenuPhase.TitleOut or MainMenuPhase.IdleOut or MainMenuPhase.Leaving => Math.Min(1.0, (double)_t / FadeTicks),
        MainMenuPhase.MenuIn => 1 - Math.Min(1.0, (double)_t / FadeTicks),
        MainMenuPhase.Menu or MainMenuPhase.IdleWait => 0,
        MainMenuPhase.Black when _overMelee => Math.Min(1.0, (double)_t / FadeTicks),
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
                Enter(Outcome switch
                {
                    MainMenuOutcome.Load => MainMenuPhase.Load,
                    MainMenuOutcome.HostNewGame or MainMenuOutcome.Melee => MainMenuPhase.Host,
                    _ => MainMenuPhase.Done,
                });
                break;
        }
    }

    private void Enter(MainMenuPhase phase)
    {
        Phase = phase;
        _t = 0;
    }

    private readonly List<MenuSound> _sounds = new();

    /// <summary>
    /// The menu sounds played since the last take, in order (stage 6c item
    /// 7): the menu's pair (restart.c: up, down and select), the New Game
    /// choice's (the port's box, as any menu's), Setup's and the join
    /// screen's (<see cref="SetupScreen.SoundPair"/>), and one failure for
    /// each character their text entries refuse. The title, the popups and
    /// the host screen have none (WaitForAnyButton; DoPopupWindow's NONE).
    /// </summary>
    public IReadOnlyList<MenuSound> TakeSounds()
    {
        var taken = _sounds.ToArray();
        _sounds.Clear();
        return taken;
    }

    private void Sound(MenuSound? sound)
    {
        if (sound is { } s)
            _sounds.Add(s);
    }

    // A text entry's failures for the key just taken (null: no entry was typed in).
    private void SoundRefusals(TextEntry? entry)
    {
        for (int i = 0; i < (entry?.Refusals ?? 0); ++i)
            _sounds.Add(MenuSound.Failure);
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
        if (Phase == MainMenuPhase.Host)
        {
            // The host screen (a popup's keys): Select or Cancel closes it, and the game shows.
            if (Hosting is null || key is not (MenuKey.Select or MenuKey.Cancel))
                return MainMenuPress.None;
            Enter(MainMenuPhase.Done);
            return MainMenuPress.Closed;
        }
        if (Phase != MainMenuPhase.Menu || key is not MenuKey k)
            return MainMenuPress.None;
        switch (Box)
        {
            case MainMenuBox.Setup:
                return PressSetup(TextKeyOf(k)) switch
                {
                    SetupPress.Leave => MainMenuPress.Closed,
                    SetupPress.Changed => MainMenuPress.Moved,
                    _ => MainMenuPress.None,
                };
            case MainMenuBox.Join:
                return PressJoin(TextKeyOf(k)) switch
                {
                    JoinPress.Leave => MainMenuPress.Closed,
                    JoinPress.Connect => MainMenuPress.Chosen,
                    JoinPress.None => MainMenuPress.None,
                    _ => MainMenuPress.Moved,
                };
            case MainMenuBox.Popup:
                // DoPopup: Select or Cancel closes it; RestartMenu's LastInputTime is set again after it.
                if (k is not (MenuKey.Select or MenuKey.Cancel))
                    return MainMenuPress.None;
                Close();
                return MainMenuPress.Closed;
            case MainMenuBox.NewGame:
                Sound(MenuPair.Menu.Of(k));
                switch (k)
                {
                    case MenuKey.Cancel:
                        Close();
                        return MainMenuPress.Closed;
                    case MenuKey.Select when JoinLit:
                        Join = new JoinScreen(JoinLines.Address, JoinLines.Port, JoinLines.Name, Joystick);
                        (Box, JoinLit) = (MainMenuBox.Join, false);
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
        Sound(MenuPair.Vertical.Of(k));   // RestartMenu's: left and right have none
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
                        Leave(MainMenuOutcome.Melee);
                        return MainMenuPress.Chosen;
                    case MainMenuItem.Setup:
                        // SetupMenu, over the menu with no fade (restart.c's SETUP_GAME).
                        (Box, Setup) = (MainMenuBox.Setup, NewSetup());
                        return MainMenuPress.Opened;
                    default:
                        Leave(MainMenuOutcome.Quit);
                        return MainMenuPress.Chosen;
                }
        }
        return MainMenuPress.None;   // Cancel and the page keys: DoRestart has none
    }

    /// <summary>
    /// A mouse button pressed (DoRestart's MouseButtonDown): on the menu,
    /// no box over it, <paramref name="message"/> in a popup (UQM's "Mouse
    /// input is not supported in UQM."); nothing elsewhere. Whether it was said.
    /// </summary>
    public bool Click(string message)
    {
        if (Phase != MainMenuPhase.Menu || Box != MainMenuBox.None)
            return false;
        Popup(message);
        return true;
    }

    private void Popup(string text) => (Box, PopupText) = (MainMenuBox.Popup, text);

    /// <summary>A message said in a popup over the menu (the settings not saved as Setup closed), if no box is over it.</summary>
    public void Tell(string message)
    {
        if (Box == MainMenuBox.None)
            Popup(message);
    }

    private void Close()
    {
        (Box, PopupText, JoinLit, Join, Setup) = (MainMenuBox.None, null, false, null, null);
        _idle = 0;
    }

    private static TextKey? TextKeyOf(MenuKey key) => key switch
    {
        MenuKey.Up => TextKey.Up,
        MenuKey.Down => TextKey.Down,
        MenuKey.Left => TextKey.Left,
        MenuKey.Right => TextKey.Right,
        MenuKey.Select => TextKey.Select,
        MenuKey.Cancel => TextKey.Cancel,
        MenuKey.PageUp => TextKey.PageUp,
        MenuKey.PageDown => TextKey.PageDown,
        _ => null,
    };

    /// <summary>
    /// A key (and the characters typed with it) to the join screen, while
    /// it's up on the menu: what it did. Its leaving (Cancel, or a refusal
    /// said) closes it, back on the menu, its lines kept for the next time
    /// (<see cref="JoinLines"/>); Connect is the client's to act on (the
    /// guest's game started), as is GaveUp (that game ended).
    /// </summary>
    public JoinPress PressJoin(TextKey? key, string? typed = null)
    {
        if (Phase != MainMenuPhase.Menu || Box != MainMenuBox.Join || Join is not { } join)
            return JoinPress.None;
        Sound(join.SoundPair.Of(key));   // DoInput's, by the pair as it was before the key
        var entry = join.Entry;
        var did = join.Press(key, typed);
        SoundRefusals(entry);
        if (did == JoinPress.Leave)
        {
            KeepJoinLines(join);
            Close();
        }
        return did;
    }

    /// <summary>
    /// A key (and the characters typed with it) to Setup, while it's up on
    /// the menu: what it did. Its leaving (Quit Setup) closes it, back on the
    /// menu with the cursor on Setup and the idle count set again (restart.c
    /// sets LastInputTime after SetupMenu); its settings are the client's to
    /// apply and keep (the screen's <see cref="SetupScreen.Settings"/>, taken before the key).
    /// </summary>
    public SetupPress PressSetup(TextKey? key, string? typed = null)
    {
        if (Phase != MainMenuPhase.Menu || Box != MainMenuBox.Setup || Setup is not { } setup)
            return SetupPress.None;
        Sound(setup.SoundPair.Of(key));
        var entry = setup.Entry;
        var did = setup.Press(key, typed);
        SoundRefusals(entry);
        if (did == SetupPress.Leave)
            Close();
        return did;
    }

    /// <summary>The key pressed while a slot of Setup's controls waits for one (<see cref="SetupScreen.Bind"/>).</summary>
    public SetupPress BindSetup(string key) =>
        Phase == MainMenuPhase.Menu && Box == MainMenuBox.Setup && Setup is { } setup ? setup.Bind(key) : SetupPress.None;

    private void KeepJoinLines(JoinScreen join) => JoinLines = (join.Address, join.PortText, join.NameKept);

    /// <summary>The join screen's game was refused, or failed to connect: the join screen says why (only while it's connecting).</summary>
    public bool JoinFailed(string why) => Box == MainMenuBox.Join && Join is { } join && join.Failed(why);

    /// <summary>The join screen's game was welcomed by the host: the menu is done at once, the game showing (only while it's connecting).</summary>
    public bool JoinAccepted()
    {
        if (Phase != MainMenuPhase.Menu || Box != MainMenuBox.Join || Join is not { Connecting: true } join)
            return false;
        KeepJoinLines(join);
        (Box, Join) = (MainMenuBox.None, null);
        Outcome = MainMenuOutcome.Join;
        Enter(MainMenuPhase.Done);
        return true;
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

    /// <summary>A save picked on the Load screen loaded: the game starts under the host screen.</summary>
    public void LoadChosen()
    {
        if (Phase == MainMenuPhase.Load)
            Enter(MainMenuPhase.Host);
    }

    // TryStartGame's fresh menu state: the cursor on New Game, no idle round, by RestartMenu's black.
    private void Fresh()
    {
        Selected = MainMenuItem.NewGame;
        _idleRound = _overMelee = false;
        (Box, PopupText, JoinLit, Join, Setup) = (MainMenuBox.None, null, false, null, null);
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

    /// <summary>The menu as words, for the status lines and the log: the entries with the lit one marked, and the box (or the host screen).</summary>
    public string Describe()
    {
        if (Phase == MainMenuPhase.Host)
            return Hosting is { } host ? string.Join(" / ", host.Lines().Where(l => l.Length > 0)) : "";
        string entries = string.Join("  ", Items.Select(i => i == Selected ? $"> {Name(i)} <" : Name(i)));
        return Box switch
        {
            MainMenuBox.NewGame => $"{ChoiceQuestion}   {(JoinLit ? ChoiceHost : $"> {ChoiceHost} <")}   {(JoinLit ? $"> {ChoiceJoin} <" : ChoiceJoin)}",
            MainMenuBox.Popup => PopupText ?? "",
            MainMenuBox.Join => Join?.Describe() ?? "",
            MainMenuBox.Setup => Setup?.Describe() ?? "",
            _ => entries,
        };
    }
}

/// <summary>
/// The main menu's testing entry (stage 6a item 5): --menu-script KEYS
/// gives the program's flow between games its keys, one a frame while it
/// takes keys (the title, the menu and its boxes, the idle credits once
/// they run, the host screen), going on from where it was each time the
/// flow comes back to the menu: up, down, left, right, select, cancel (the
/// menu keys), key (any other key: the title takes it) and wait:N (N frames
/// with no key), separated by commas; for the join screen's text entries
/// (stage 6a item 6) also pageup, pagedown, home, end, delete, backspace
/// and type:TEXT (TEXT's characters typed one a frame), which do nothing
/// elsewhere; Setup (stage 6a item 7) takes the menu keys, delete (a
/// control's slot cleared), the text entries' and bind:NAME (the key a
/// control's slot waits for, by the keyboard's name for it: bind:W,
/// "bind:Kp 8"). While the join screen connects the script waits for the
/// host's answer, but for a cancel, which gives the connection up (a wait:N
/// before it still counts its frames). The Load screen's keys are
/// --save-screen-keys'.
/// </summary>
public sealed record MainMenuScript(IReadOnlyList<MainMenuScript.Step> Steps)
{
    /// <summary>
    /// A key (null Key: none of the menu's; <paramref name="Any"/>: any
    /// other key), the join screen's and Setup's key (<paramref name="Edit"/>)
    /// and the character typed (<paramref name="Typed"/>), the key a Setup
    /// control's slot waits for (<paramref name="Bind"/>), or a wait of Frames frames.
    /// </summary>
    public sealed record Step(MenuKey? Key, bool Any = false, int Frames = 0, TextKey? Edit = null, string? Typed = null, string? Bind = null);

    public static MainMenuScript Parse(string text)
    {
        var steps = new List<Step>();
        foreach (var raw in text.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (raw.TrimStart() is var typing && typing.StartsWith("type:", StringComparison.Ordinal))
            {
                if (typing.Length == 5)
                    throw new ArgumentException("--menu-script's type: has no text");
                foreach (var rune in typing[5..].EnumerateRunes())
                    steps.Add(new Step(null, Typed: rune.ToString()));
                continue;
            }
            string part = raw.Trim();
            if (part.StartsWith("bind:", StringComparison.Ordinal))
            {
                if (part.Length == 5)
                    throw new ArgumentException("--menu-script's bind: has no key");
                steps.Add(new Step(null, Bind: part[5..]));
                continue;
            }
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
                "up" => new Step(MenuKey.Up, Edit: TextKey.Up),
                "down" => new Step(MenuKey.Down, Edit: TextKey.Down),
                "left" => new Step(MenuKey.Left, Edit: TextKey.Left),
                "right" => new Step(MenuKey.Right, Edit: TextKey.Right),
                "select" => new Step(MenuKey.Select, Edit: TextKey.Select),
                "cancel" => new Step(MenuKey.Cancel, Edit: TextKey.Cancel),
                "pageup" => new Step(null, Edit: TextKey.PageUp),
                "pagedown" => new Step(null, Edit: TextKey.PageDown),
                "home" => new Step(null, Edit: TextKey.Home),
                "end" => new Step(null, Edit: TextKey.End),
                "delete" => new Step(null, Edit: TextKey.Delete),
                "backspace" => new Step(null, Edit: TextKey.Backspace),
                "key" => new Step(null, Any: true),
                _ => throw new ArgumentException($"--menu-script has no step \"{part}\" (up, down, left, right, select, cancel, key, "
                                                 + "wait:N; for the join screen and Setup pageup, pagedown, home, end, delete, backspace, "
                                                 + "type:TEXT; for Setup bind:NAME)"),
            });
        }
        return new MainMenuScript(steps);
    }
}
