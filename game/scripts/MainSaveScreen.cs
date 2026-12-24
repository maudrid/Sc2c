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
using Crateris.Core.Content;
using Crateris.Core.Session;
using Crateris.Core.Uqm;
using Crateris.Core.World;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The save/load screen (stage 6a item 2): the host's (the stage 6 plan's
/// rule 1), over the space window, opened by the game menu's Save and Load
/// (item 3), or by the testing entry --save-screen. Saving writes the
/// host's game to the slot picked (<see cref="SaveSlots"/>); loading puts
/// "Loading . . ." up and, the frame after, loads the save picked into the
/// running game, the server kept, guests and all (item 4:
/// <see cref="HostSession.LoadInSession"/>), or, if it won't load, goes
/// back to the list saying why (UQM's failed load), the game as it was.
/// Opened from the game menu, a solo host's game is held while it's up (item 3:
/// <see cref="HostSession.MenuHold"/>); with guests, or opened by
/// --save-screen, it runs on; the host's ship takes no keys while the
/// screen is up.
/// The game menu's quit and "Really Quit?" are here too. The main menu's
/// Load Game opens it too (stage 6a item 5), with no game under it: a load
/// starts the host's game with the save picked, a cancel goes back to the
/// main menu.
/// </summary>
public partial class Main
{
    private SaveScreenView _saveView = null!;
    private SaveScreenDrawing? _saveScreen;

    // lastUsedSlot: where the next screen opens, kept while the program runs (as UQM's static).
    private SavePick? _lastSaveSlot;
    private string? _lastSaveGame;   // an autosave's game: its place in the list changes

    // A load picked: "Loading . . ." is up, the load made the next frame (stage 6a item 4).
    private bool _loadPending;

    // --save-screen-keys: the next step to give the screen.
    private int _saveScriptStep;
    private bool _saveScriptOpened;

    // Whether the screen up was opened by the game menu (it's told when the screen closes), not --save-screen.
    private bool _saveFromMenu;

    // Whether the screen up is the main menu's Load Game's (stage 6a item 5): no game under it.
    private bool _saveFromMainMenu;

    // The frame the screen up opened: its keys from the frame after.
    private long _saveOpenedAt = -1;

    /// <summary>Whether the save/load screen is up (it has the keys).</summary>
    private bool SaveScreenUp => _saveScreen is not null;

    private void MakeSaveView(Vector2 systemScreenAt)
    {
        _saveView = new SaveScreenView { Position = systemScreenAt, WindowScale = SisScreen.Scale, Visible = false };
        AddChild(_saveView);
    }

    /// <summary>
    /// Opens the host's Save or Load screen on the last slot used (none yet:
    /// the top of its list): the slots and (loading) the autosaves read from the saves' folder. False
    /// if it can't open: not the host, no content, or one already up.
    /// </summary>
    private bool OpenSaveScreen(bool saving, bool fromMenu = false, bool mainMenu = false)
    {
        if ((!mainMenu && (_host is null || _player is null)) || _saveScreen is not null || _saveView.NewCanvas() is not { } canvas
                || _saveView.Strings is not { } strings)
            return false;
        var autosaves = saving ? Array.Empty<SaveSummary>() : _saves.ListAutosaves().Select(a => a.Summary).ToArray();
        var model = new SaveScreen(saving, _lastSaveSlot, _saves.ListSlots(), autosaves, _saveView.Joystick, _lastSaveGame);
        _saveScreen = new SaveScreenDrawing(canvas, model, SaveScreenGameNow(strings), i => strings[i], _saveView.Font, SummaryPlace, YardRace,
            race => _systems.StoryRules?.RaceIndex(race) ?? -1,
            () => (_saves.ListSlots(), saving ? Array.Empty<SaveSummary>() : _saves.ListAutosaves().Select(a => a.Summary).ToArray()));
        _saveScreen.Open();
        _saveView.Open(_saveScreen);
        _saveFromMenu = fromMenu;
        _saveFromMainMenu = mainMenu;
        _saveOpenedAt = _frames;
        Log($"The {(saving ? "Save" : "Load")} screen opened on {Pick(model.Cursor)}");
        return true;
    }

    // The game the screen draws over (the date, RU or date, the bomb): taken each frame for the next redraw, as the world
    // runs on under the screen (UQM's stands still), so the naming line, redrawn as the name is kept, has the save's date.
    private SaveScreenGame SaveScreenGameNow(GameStrings strings)
    {
        if (_host is null)
        {
            // The main menu's Load (stage 6a item 5): no game yet, as UQM's load from its main menu has a new game's
            // start under its screen (InitGameClock's date).
            return new SaveScreenGame(NewGameYear, NewGameMonth, NewGameDay, StatusMessageMode.Date, 0,
                ShipNames.FlagshipDefault(strings), ShipNames.CommanderDefault(strings));
        }
        var clock = _host.World.Clock;
        int bomb = _host.World.Story?.Get("CHMMR_BOMB_STATE") ?? 0;
        return new SaveScreenGame(clock.Year, clock.Month, clock.Day,
            _player?.Screen == PlayerScreen.Starbase ? StatusMessageMode.ResourceUnits : StatusMessageMode.Date, bomb,
            ShipNames.FlagshipDefault(strings), ShipNames.CommanderDefault(strings));
    }

    // A new game's date (UQM's InitGameClock), under the main menu's Load screen.
    private const int NewGameYear = 2155, NewGameMonth = 2, NewGameDay = 17;

    private static string Pick(SavePick p) => p.Autosave ? $"autosave {p.Index + 1}" : $"slot {p.Index}";

    // Where a save is, as DrawSavegameSummary writes it: in a system, its star (FindStar's) and cluster; else the place.
    private SummaryPlace SummaryPlace(SaveSummary s)
    {
        var map = _systems.Map;
        string planet = "";
        try
        {
            planet = s.PlanetName(_names, map);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or IndexOutOfRangeException)
        {
            planet = "";   // a world the save names that isn't one: no name
        }
        bool system = s.Activity is SaveActivity.LastBattle or SaveActivity.Interplanetary or SaveActivity.PlanetOrbit
            or SaveActivity.Starbase;
        if (system && s.Star is int star && star >= 0 && star < map.Stars.Count)
            return new SummaryPlace(_names.Cluster(map.Stars[star]), map.Stars[star].X, map.Stars[star].Y, planet);
        return new SummaryPlace("", Units.LogXToUniverse(s.LogX), Units.LogYToUniverse(s.LogY), planet);
    }

    // The host's game to a slot, named: false (with why) if there's no game to save (lost, won), the save can't be
    // made, a testing start has no saves' folder of its own (the user folder untouched), or the file can't be written.
    private bool SaveToSlot(int slot, string name, out string? error)
    {
        error = null;
        if (_host is null)
        {
            error = "not the host";
            return false;
        }
        if (!_menuGame && _options.StartsNewGame && _options.SavesPath is null)
        {
            // Its autosave may go to a --save file, but its slots only to a --saves folder: never the user folder's (a
            // game the main menu started is the player's own, saved as any: stage 6a item 5).
            error = "a testing start saves to a slot only in a --saves folder";
            return false;
        }
        string? json;
        try
        {
            json = _host.SaveJson(name);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException)
        {
            error = e.Message;
            return false;
        }
        if (json is null)
        {
            error = "the game is over";
            return false;
        }
        return _saves.TryWriteSlot(slot, json, out error);
    }

    /// <summary>A key (and the characters it typed) to the screen up, and what it leads to done.</summary>
    private void SaveScreenPress(SaveKey? key, string? typed)
    {
        if (_saveScreen is not { } screen || _loadPending)
            return;
        var r = screen.Press(key, typed);
        HearMenu(screen.Screen.Sounds);
        if (r == SaveScreenResult.Save)
        {
            var (pick, name) = screen.Screen.Pending;
            bool ok = SaveToSlot(pick.Index, name, out string? error);
            Log(ok ? $"Saved the game in slot {pick.Index}, named \"{name}\"" : $"The game couldn't be saved in slot {pick.Index}: {error}");
            r = screen.Saved(ok);
        }
        else if (r == SaveScreenResult.Load)
        {
            Log($"Loading {Pick(screen.Screen.Pending.Pick)}");
            _loadPending = true;
        }
        if (r == SaveScreenResult.Closed)
            CloseSaveScreen();
        _saveView.Paint();
    }

    private void CloseSaveScreen()
    {
        if (_saveScreen is not { } screen)
            return;
        if (screen.Screen.LastUsed is { } used)   // (none: the Save screen, which has no autosaves, left with an autosave the last used)
            (_lastSaveSlot, _lastSaveGame) = (used, screen.Screen.LastUsedGame);
        Log($"The {(screen.Screen.Saving ? "Save" : "Load")} screen closed{(!screen.Screen.Success ? "" : screen.Screen.Saving ? ", the game saved" : ", the game loaded")}");
        _saveScreen = null;
        _saveView.Close();
        _loadPending = false;
        if (_saveFromMenu)
            _player?.SaveScreenClosed(screen.Screen.Success);   // the game menu back, or closed after a save
        _saveFromMenu = false;
        // The main menu's Load left with no load: back to the menu (stage 6a item 5; a load goes on to its game).
        if (_saveFromMainMenu && !screen.Screen.Success)
            _menu?.LoadClosed();
        _saveFromMainMenu = false;
    }

    /// <summary>
    /// Each frame: the save/load screen the player's game menu asks for
    /// opened (stage 6a item 3; one that can't open said, the menu back),
    /// the screen closed if the game menu has gone under it (what it was
    /// opened from gone), and the player's "Really Quit?" answered Yes:
    /// the game ends: the host's autosave saved and the guests let go ("The
    /// host closed the game."), a guest's a disconnect; then the main menu
    /// (stage 6a item 5).
    /// </summary>
    private void FollowGameMenu(PlayerSession player)
    {
        if (player.TakeSaveScreen() is bool saving && !OpenSaveScreen(saving, fromMenu: true))
        {
            Log("The game menu's save/load screen couldn't open (no content?)");
            player.SaveScreenClosed(false);
            player.Notify("The save/load screen couldn't be opened.");
        }
        if (_saveFromMenu && _saveScreen is not null && !player.SaveScreenUp)
            CloseSaveScreen();
        if (player.TakeQuit())
        {
            Log(_host != null ? "The host quits: the game ends" : "Quitting: the game ends");
            EndGame(null, 0);
        }
    }

    /// <summary>
    /// Loading in a session (stage 6a item 4): the save picked on the Load
    /// screen up replaces the running game (<see cref="HostSession.LoadInSession"/>),
    /// the screen closed, every view and the host's session afresh, each
    /// guest told (GameLoaded) to rejoin; one that won't read or load (gone,
    /// damaged or of another version since it was listed) is UQM's failed
    /// load: back to the list, read afresh, the problem said, the game as it was.
    /// </summary>
    private void LoadPicked(SaveScreenDrawing screen)
    {
        if (_saveFromMainMenu)
        {
            MainMenuLoadPicked(screen);
            return;
        }
        _loadPending = false;
        var pick = screen.Screen.Pending.Pick;
        var summary = screen.Screen.At(pick);
        string path = pick.Autosave && summary is not null ? _saves.AutosavePath(summary.GameId) : _saves.SlotPath(pick.Index);
        IReadOnlyList<long>? told = null;
        string? why = null;
        if (_host is null)
            why = "not the host";
        else if (!SaveSlots.TryRead(path, out string? json, out string? error))
            why = error;
        else
        {
            try
            {
                told = _host.LoadInSession(json!, _systems, _shapes);
            }
            catch (Exception e)
            {
                why = e.Message;
            }
        }
        if (told is null)
        {
            Log($"The game in {Pick(pick)} couldn't be loaded: {why}");
            screen.Loaded(false);
            _player?.Notify($"The saved game couldn't be loaded: {why}", 20);   // (UQM says nothing: a TODO in PickGame)
            _saveView.Paint();
            return;
        }
        screen.Loaded(true);
        Log($"Loaded {Pick(pick)}{(summary is { Name.Length: > 0 } ? $" (\"{summary.Name}\")" : "")} into the running game: game {_host!.World.GameId}");
        ResetForLoadedGame(_host.Game);   // the screen closed with the rest
        var player = _player!;
        _playerId = player.PlayerId = _host.HostId;   // the save belongs to its host
        player.Fleet = _host.World.RosterFor(_host.HostId);
        player.PickScreen = _host.World.PickScreenFor(_host.HostId);
        player.Notify($"Loaded the saved game{(summary is { Name.Length: > 0 } ? $" \"{summary.Name}\"" : "")}.");
        _inputDelay = _host.World.Settings.InputDelayFrames;
        _saveTimer = 0;   // the loaded game's autosave a minute on (to its own game id: SaveGame)
        player.Observe(_host.World.Snapshot());
        if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer)
            foreach (long peer in told)
                RpcId(peer, MethodName.GameLoaded, _host.Game);
    }

    /// <summary>
    /// Each frame: a load picked made (stage 6a item 4), --save-screen's
    /// screen opened, and --save-screen-keys' keys given to the screen up,
    /// however it was opened (the game menu's too), one a frame.
    /// </summary>
    private void FollowSaveScreen()
    {
        if (_saveScreen is { } up && _saveView.Strings is { } gs)
            up.Game = SaveScreenGameNow(gs);
        if (_saveScreen is { } screen && _loadPending)
        {
            LoadPicked(screen);
            return;
        }
        if (_options.SaveScreen is not { } script || (_host is null && !_saveFromMainMenu))
            return;
        // --save-screen's own opening is the command line's game's (testing), never a game the main menu started,
        // nor the main menu's Load screen between games (_menuGame still says how the last game began).
        if (!_saveScriptOpened && script.Saving is bool saving && _host is not null && !_menuGame)
        {
            if (_frames >= script.Frame)
            {
                _saveScriptOpened = true;
                if (!OpenSaveScreen(saving))
                    Log("--save-screen: the screen couldn't open (no content?)");
            }
            return;
        }
        if (_saveScreen is null || _saveOpenedAt == _frames || _loadPending || _saveScriptStep >= script.Steps.Count)
            return;
        var (key, typed) = script.Steps[_saveScriptStep++];
        SaveScreenPress(key, typed);
    }

    private readonly SaveScreenKeys _saveKeys = new();

    /// <summary>Whether the --save-screen-keys have keys left for the screen up (a headless run waits for them).</summary>
    private bool SaveScriptKeysLeft => _options.SaveScreen is { } script && _saveScriptStep < script.Steps.Count;

    /// <summary>A key going down while the screen is up, as <see cref="SaveScreenKeys"/> takes it.</summary>
    private void SaveScreenKey(InputEventKey k)
    {
        if (_saveKeys.Down(SaveInput(k.Keycode), (int)k.Unicode, k.Echo, _saveScreen?.Screen.State) is { } press)
            SaveScreenPress(press.Key, press.Typed);
    }

    /// <summary>A key coming up, wherever the screen is (a select key held on is let go).</summary>
    private void SaveScreenKeyUp(Key key) => _saveKeys.Up(SaveInput(key));

    private static SaveInputKey SaveInput(Key key) => key switch
    {
        Key.Up => SaveInputKey.Up,
        Key.Down => SaveInputKey.Down,
        Key.Left => SaveInputKey.Left,
        Key.Right => SaveInputKey.Right,
        Key.Pageup => SaveInputKey.PageUp,
        Key.Pagedown => SaveInputKey.PageDown,
        Key.Enter or Key.KpEnter => SaveInputKey.Enter,
        Key.Escape => SaveInputKey.Escape,
        Key.Home => SaveInputKey.Home,
        Key.End => SaveInputKey.End,
        Key.Delete => SaveInputKey.Delete,
        Key.Backspace => SaveInputKey.Backspace,
        Key.Space => SaveInputKey.Space,
        _ => SaveInputKey.Other,
    };
}
