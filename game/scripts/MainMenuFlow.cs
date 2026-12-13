// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.Collections.Generic;
using System.Linq;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The program's flow between games (stage 6a item 5, the stage 6 plan's
/// rule 7): a start with no option naming a game shows the title and the
/// main menu (<see cref="MainMenu"/>, drawn by <see cref="MainMenuView"/>);
/// New Game hosts a new game (with the intro), Load Game opens the Load
/// screen and hosts the save picked, Quit ends the program; the idle
/// timeout plays the title and <c>Credits (FALSE)</c>. Every game ends back
/// at the menu, however it started (the game over left, the credits over,
/// a quit answered Yes, the host gone, a refused join), each client at its
/// own end: the game is torn down first (the host's autosave saved, the
/// server or the connection closed, the UPnP forwarding taken back, every
/// view reset), so the next one starts afresh in the same process. A
/// testing run's keys come from --menu-script; a headless one, or one with
/// --report, at the menu (or its Load screen) with none left ends there,
/// and the frame limit between games exits with the last game's code.
/// </summary>
public partial class Main
{
    private MainMenu? _menu;
    private MainMenuView _menuView = null!;
    private string _ownPlayerId = "";
    private bool _menuGame;           // the game running was started by the main menu (no testing start)
    private int _gameNumber;          // counts the games ended, so a timer of a game gone does nothing to the next
    private int _gamesStarted, _menuVisits;
    private int _menuExitCode;        // a testing run ending at the menu (no key left, the frame limit): 1 after a failed game
    private Dictionary<string, object?>? _lastGameReport;

    // --menu-script: the next step, the frames a wait has left, the phase seen and the frame it was first seen.
    private int _menuStep, _menuWait;
    private MainMenuPhase? _menuPhaseSeen;
    private long _menuPhaseFrame;

    // The main menu's Load: the save picked and loaded, hosted once the flow is done; a load that failed, said.
    private (HostSession Session, string Path)? _menuLoaded;
    private string? _menuLoadProblem;

    /// <summary>After the content: the title and the main menu, or the game the command line names.</summary>
    private void BeginProgram()
    {
        if (_options.ShowsMenu)
            OpenMainMenu(MainMenu.AtStart());
        else
            StartGame();
    }

    private void OpenMainMenu(MainMenu menu)
    {
        _menu = menu;
        ++_menuVisits;
        _menuPhaseSeen = null;
        _menuView.Show(menu);
    }

    /// <summary>Whether the --menu-script has keys left (the keyboard's are ignored meanwhile, as a --script's are).</summary>
    private bool MenuScripted => _options.MenuScript is { } script && (_menuStep < script.Steps.Count || _menuWait > 0);

    /// <summary>
    /// Each frame between games: the script's key, the time passing, and
    /// what the flow comes to done: the idle credits run, the Load screen
    /// opened, a game started or the program ended.
    /// </summary>
    private void FollowMainMenu()
    {
        var menu = _menu!;
        NoteMenuPhase(menu);
        MenuScriptStep(menu);
        menu.Advance(Math.Max(1, MainMenu.OneSecond / Engine.PhysicsTicksPerSecond));
        NoteMenuPhase(menu);
        switch (menu.Phase)
        {
            case MainMenuPhase.Credits:
                if (!_creditsView.Started)
                {
                    _creditsView.Reset();
                    _creditsView.Start(withOutTakes: false);
                }
                _creditsView.Follow();
                if (_creditsView.Done || _creditsView.Broken)
                {
                    _creditsView.Reset();
                    menu.CreditsOver();
                    NoteMenuPhase(menu);
                }
                break;
            case MainMenuPhase.Load:
                if (!SaveScreenUp && _menuLoaded is null)
                {
                    _menuLoadProblem = null;
                    if (!OpenSaveScreen(saving: false, mainMenu: true))
                    {
                        Log("Load Game: the Load screen couldn't open (no content?)");
                        menu.LoadClosed();
                        NoteMenuPhase(menu);
                    }
                }
                if (SaveScreenUp)
                    FollowSaveScreen();
                break;
        }
        if (menu.Phase == MainMenuPhase.Done)
        {
            _menu = null;
            _menuView.Show(null);
            switch (menu.Outcome)
            {
                case MainMenuOutcome.Quit:
                    Log("Main menu: Quit: the program ends");
                    Finish(0);
                    return;
                case MainMenuOutcome.Load when _menuLoaded is var (loaded, path):
                    _menuLoaded = null;
                    StartGame(fromMenu: true, loaded, path);
                    return;
                default:
                    StartGame(fromMenu: true);
                    return;
            }
        }
        _menuView.Show(menu);
        // A testing run with no key left to press would stay at the menu, or its Load screen, for ever: it ends there
        // (code 1 if the game before it ended in a failure), its report written.
        if (EndsWithNoKey && menu.Phase == MainMenuPhase.Menu && !MenuScripted)
        {
            Log("The main menu, with no key to press (a testing run): the program ends");
            Finish(_menuExitCode);
        }
        else if (EndsWithNoKey && menu.Phase == MainMenuPhase.Load && SaveScreenUp && !SaveScriptKeysLeft && !_loadPending)
        {
            Log("The main menu's Load screen, with no key to press (a testing run): the program ends");
            Finish(_menuExitCode);
        }
    }

    /// <summary>
    /// Whether a run ends at the main menu once no script key is left: a
    /// headless one, or a windowed testing run with --report (its report
    /// written; one with --quit-after alone stays to its frame limit, for a
    /// screenshot). One a person plays stays until Quit or the window's close.
    /// </summary>
    private bool EndsWithNoKey => Headless || _options.ReportPath != null;

    // The flow's phase logged as it changes, and the frame each phase was first seen (a script's key waits a frame).
    private void NoteMenuPhase(MainMenu menu)
    {
        if (menu.Phase == _menuPhaseSeen)
            return;
        _menuPhaseFrame = _frames;
        _menuPhaseSeen = menu.Phase;
        switch (menu.Phase)
        {
            case MainMenuPhase.Title:
                Log(menu.IdleRound ? "The main menu idle: the title" : "The title");
                break;
            case MainMenuPhase.Menu:
                Log($"The main menu: {menu.Describe()}");
                break;
            case MainMenuPhase.IdleWait:
                Log("The main menu idle 20 s: the title and the credits");
                break;
            case MainMenuPhase.Load:
                Log("Load Game: the Load screen");
                break;
        }
    }

    // The --menu-script's next step, one a frame while the flow takes keys (from the frame after it came to that phase).
    private void MenuScriptStep(MainMenu menu)
    {
        if (_options.MenuScript is not { } script)
            return;
        if (_menuWait > 0)
        {
            --_menuWait;
            return;
        }
        if (_menuStep >= script.Steps.Count || _frames <= _menuPhaseFrame)
            return;
        var step = script.Steps[_menuStep];
        if (step.Frames > 0)
        {
            ++_menuStep;
            _menuWait = step.Frames - 1;
            return;
        }
        if (menu.Phase == MainMenuPhase.Credits)
        {
            if (!_creditsView.Started || step.Key is not MenuKey key)
                return;
            ++_menuStep;
            if (CreditsKeyOfMenu(key) is CreditsKey c)
                _creditsView.Press(c);
            Log($"--menu-script: {key} to the credits");
            return;
        }
        if (!menu.TakesKeys)
            return;
        ++_menuStep;
        PressMainMenu(menu, step.Key);
    }

    private static CreditsKey? CreditsKeyOfMenu(MenuKey key) => key switch
    {
        MenuKey.Cancel => CreditsKey.Cancel,
        MenuKey.Select => CreditsKey.Select,
        MenuKey.Up => CreditsKey.Up,
        MenuKey.Down => CreditsKey.Down,
        MenuKey.Left => CreditsKey.Left,
        MenuKey.Right => CreditsKey.Right,
        _ => null,
    };

    // A key to the flow, logged with what it did.
    private void PressMainMenu(MainMenu menu, MenuKey? key)
    {
        var before = (menu.Phase, menu.Box, menu.Selected);
        var did = menu.Press(key);
        if (did == MainMenuPress.None)
            return;
        if (before.Phase == MainMenuPhase.Title)
            Log("The title: a key");
        else if (did == MainMenuPress.Chosen)
            Log(menu.Outcome switch
            {
                MainMenuOutcome.HostNewGame => "New Game: Host: a new game",
                MainMenuOutcome.Load => "Main menu: Load Game",
                _ => "Main menu: Quit",
            });
        else if (did == MainMenuPress.Opened && menu.Box == MainMenuBox.Popup)
            Log($"Main menu: {(before.Box == MainMenuBox.NewGame ? "New Game: Join" : MainMenu.Name(before.Selected))}: {menu.PopupText}");
        else
            Log($"The main menu: {menu.Describe()}");
        NoteMenuPhase(menu);
    }

    /// <summary>A key going down between games (not over the about screen).</summary>
    private void MainMenuKey(InputEventKey k)
    {
        var menu = _menu!;
        if (SaveScreenUp)
        {
            SaveScreenKey(k);
            _taken.Take((long)k.Keycode);
            return;
        }
        if (!_taken.Pass((long)k.Keycode, k.Echo))
            return;   // held since it went down in the game that ended, or into the about screen
        if (MenuScripted)
            return;
        if (menu.Phase == MainMenuPhase.Credits)
        {
            if (!k.Echo && CreditsKeyOf(k.Keycode) is CreditsKey c)
                _creditsView.Press(c);
            return;
        }
        var key = MenuKeyOf(k.Keycode);
        // A held Up or Down repeats (UQM's menu repeat); nothing else does.
        if (k.Echo && key is not (MenuKey.Up or MenuKey.Down))
            return;
        if (menu.Phase == MainMenuPhase.Title || key is not null)
            PressMainMenu(menu, key);
    }

    /// <summary>The status lines between games: shown only under the main menu's Load screen.</summary>
    private string MenuStatus() =>
        "Load Game: Enter loads the game picked; Esc goes back to the main menu."
        + (_menuLoadProblem is { } why ? $"\n{why}" : "");

    /// <summary>
    /// The main menu's Load (stage 6a item 5): the save picked read and
    /// loaded as a host's game, which starts once the screen closes; one
    /// that won't read or load (gone, damaged or of another version since it
    /// was listed) is UQM's failed load: back to the list, the problem said.
    /// </summary>
    private void MainMenuLoadPicked(SaveScreenDrawing screen)
    {
        _loadPending = false;
        var pick = screen.Screen.Pending.Pick;
        var summary = screen.Screen.At(pick);
        string path = pick.Autosave && summary is not null ? _saves.AutosavePath(summary.GameId) : _saves.SlotPath(pick.Index);
        HostSession? loaded = null;
        string? why = null;
        if (!SaveSlots.TryRead(path, out string? json, out string? error))
            why = error;
        else
        {
            try
            {
                loaded = HostSession.Load(json!, _name, _systems, _shapes);
            }
            catch (Exception e)
            {
                why = e.Message;
            }
        }
        if (loaded is null)
        {
            Log($"The game in {Pick(pick)} couldn't be loaded: {why}");
            screen.Loaded(false);
            _menuLoadProblem = $"The saved game couldn't be loaded: {why}";
            _saveView.Paint();
            return;
        }
        screen.Loaded(true);
        Log($"Load Game: {Pick(pick)}{(summary is { Name.Length: > 0 } ? $" (\"{summary.Name}\")" : "")} loaded: game {loaded.World.GameId}");
        _menuLoaded = (loaded, path);
        CloseSaveScreen();
        _menu?.LoadChosen();
    }

    /// <summary>
    /// The game ends, back to the main menu (stage 6a item 5): the host's
    /// autosave saved (none once the game is over), the report's account of
    /// the game kept, the server or the connection closed (the guests let
    /// go: "The host closed the game."), the UPnP forwarding taken back,
    /// every view reset and hidden, the keys held taken; then the menu,
    /// saying <paramref name="why"/> if given. <paramref name="code"/> is
    /// the exit code of a testing run that ends at the menu (headless or
    /// with --report and no key left, or at its frame limit).
    /// </summary>
    private void EndGame(string? why, int code)
    {
        if (_host is null && _player is null)
            return;
        SaveGame();
        _lastGameReport = GameReport();
        ResetViews();
        ++_gameNumber;
        bool wasHost = _host != null;
        _host = null;
        _player = null;   // (nothing of the old game acts from here: every handler asks for the game running)
        if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer enet)
            enet.Close();
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        ClosePortWithUpnp();
        _welcome = null;
        _connected = false;
        _failure = null;
        _failing = false;
        _quitWhenLetGo = false;
        _introJoinAsked = false;
        _rejoiningLoad = false;
        _firstJoinFrame = -1;
        _saveTimer = 0;
        _lastHostFrameMs = 0;
        _badSnapshots = _battleSnapshots = _mostBattleBytes = _mostMarks = _mostOwnMarks = 0;
        _snapshotBytes = 0;
        _endingView.Reset();
        _creditsView.Reset();
        _gameOverView.Follow(false, 0);
        HideGameViews();
        _taken.TakeHeld(_down.Select(d => ((long)d.Key, (long)d.Value)), shut: true, except: (long)Key.F1);
        _menuExitCode = code;
        Log($"{(wasHost ? "The host's game" : "The game")} is over: the main menu{(why is not null ? $" ({why})" : "")}");
        OpenMainMenu(MainMenu.AfterGame(why));
        // A testing run (headless, or with --report) with no key left to press would stay at the menu for ever: it ends as
        // the game does (as before the main menu, so its report and exit code are the game's: 1 after a failure).
        if (EndsWithNoKey && !MenuScripted)
        {
            Log("The main menu, with no key to press (a testing run): the program ends");
            Finish(code);
        }
    }

    /// <summary>The game ends after <paramref name="seconds"/> (if it's still the game running then).</summary>
    private void EndGameLater(double seconds, string? why, int code)
    {
        int game = _gameNumber;
        GetTree().CreateTimer(seconds).Timeout += () =>
        {
            if (_running && game == _gameNumber)
                EndGame(why, code);
        };
    }

    // Every view of the game hidden (the menu's picture covers the window, but its Load screen shows the backdrop).
    private void HideGameViews()
    {
        foreach (CanvasItem v in new CanvasItem[]
                 {
                     _view, _systemView, _orbitView, _planetsideView, _reportView, _commView, _encounterView, _sellingView,
                     _givingView, _rescueView, _devicesView, _flightMenuView, _starbaseView, _battleView, _logView,
                     _gameMenuView, _gameOverView, _introView, _boxNotice,
                 })
            v.Visible = false;
        _fadeRect.Color = new Color(0, 0, 0, 0);
        _flashRect.Color = new Color(1, 1, 1, 0);
        _paused.Visible = false;
    }

    /// <summary>The report's account of the flow between games.</summary>
    private object MenuReport() => new
    {
        shown = _options.ShowsMenu,
        visits = _menuVisits,
        games = _gamesStarted,
        phase = _menu?.Phase.ToString(),
        selected = _menu?.Selected.ToString(),
        script_left = _options.MenuScript is { } script ? script.Steps.Count - _menuStep : 0,
    };
}
