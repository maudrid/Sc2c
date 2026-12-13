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
/// host's game to the slot picked (<see cref="SaveSlots"/>); loading a save
/// into the running game comes with item 4, so a load picked shows
/// "Loading . . ." and goes back to the list, saying so. Opened from the
/// game menu, a solo host's game is held while it's up (item 3:
/// <see cref="HostSession.MenuHold"/>); with guests, or opened by
/// --save-screen, it runs on; the host's ship takes no keys while the
/// screen is up.
/// The game menu's quit and "Really Quit?" are here too.
/// </summary>
public partial class Main
{
    private SaveScreenView _saveView = null!;
    private SaveScreenDrawing? _saveScreen;

    // lastUsedSlot: where the next screen opens, kept while the program runs (as UQM's static).
    private SavePick _lastSaveSlot = SavePick.Slot(0);

    // A load picked: frames left with "Loading . . ." up before the screen goes back to its list.
    private int _loadingFrames = -1;
    private const int LoadingFrames = 24;

    // --save-screen-keys: the next step to give the screen.
    private int _saveScriptStep;
    private bool _saveScriptOpened;

    // Whether the screen up was opened by the game menu (it's told when the screen closes), not --save-screen.
    private bool _saveFromMenu;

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
    /// Opens the host's Save or Load screen on the last slot used: the
    /// slots and (loading) the autosaves read from the saves' folder. False
    /// if it can't open: not the host, no content, or one already up.
    /// </summary>
    private bool OpenSaveScreen(bool saving, bool fromMenu = false)
    {
        if (_host is null || _player is null || _saveScreen is not null || _saveView.NewCanvas() is not { } canvas
                || _saveView.Strings is not { } strings)
            return false;
        var autosaves = saving ? Array.Empty<SaveSummary>() : _saves.ListAutosaves().Select(a => a.Summary).ToArray();
        var model = new SaveScreen(saving, _lastSaveSlot, _saves.ListSlots(), autosaves, _saveView.Joystick);
        _saveScreen = new SaveScreenDrawing(canvas, model, SaveScreenGameNow(strings), i => strings[i], _saveView.Font, SummaryPlace, YardRace,
            race => _systems.StoryRules?.RaceIndex(race) ?? -1,
            () => (_saves.ListSlots(), saving ? Array.Empty<SaveSummary>() : _saves.ListAutosaves().Select(a => a.Summary).ToArray()));
        _saveScreen.Open();
        _saveView.Open(_saveScreen);
        _saveFromMenu = fromMenu;
        _saveOpenedAt = _frames;
        Log($"The {(saving ? "Save" : "Load")} screen opened on {Pick(model.Cursor)}");
        return true;
    }

    // The game the screen draws over (the date, RU or date, the bomb): taken each frame for the next redraw, as the world
    // runs on under the screen (UQM's stands still), so the naming line, redrawn as the name is kept, has the save's date.
    private SaveScreenGame SaveScreenGameNow(GameStrings strings)
    {
        var clock = _host!.World.Clock;
        int bomb = _host.World.Story?.Get("CHMMR_BOMB_STATE") ?? 0;
        return new SaveScreenGame(clock.Year, clock.Month, clock.Day,
            _player?.Screen == PlayerScreen.Starbase ? StatusMessageMode.ResourceUnits : StatusMessageMode.Date, bomb,
            ShipNames.FlagshipDefault(strings), ShipNames.CommanderDefault(strings));
    }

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
        if (_options.StartsNewGame && _options.SavesPath is null)
        {
            // Its autosave may go to a --save file, but its slots only to a --saves folder: never the user folder's.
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
        if (_saveScreen is not { } screen || _loadingFrames >= 0)
            return;
        var r = screen.Press(key, typed);
        if (r == SaveScreenResult.Save)
        {
            var (pick, name) = screen.Screen.Pending;
            bool ok = SaveToSlot(pick.Index, name, out string? error);
            Log(ok ? $"Saved the game in slot {pick.Index}, named \"{name}\"" : $"The game couldn't be saved in slot {pick.Index}: {error}");
            r = screen.Saved(ok);
        }
        else if (r == SaveScreenResult.Load)
        {
            Log($"Loading {Pick(screen.Screen.Pending.Pick)} into the running game comes with stage 6a item 4");
            _loadingFrames = LoadingFrames;
        }
        if (r == SaveScreenResult.Closed)
            CloseSaveScreen();
        _saveView.Paint();
    }

    private void CloseSaveScreen()
    {
        if (_saveScreen is not { } screen)
            return;
        _lastSaveSlot = screen.Screen.LastUsed;
        Log($"The {(screen.Screen.Saving ? "Save" : "Load")} screen closed{(screen.Screen.Success ? ", the game saved" : "")}");
        _saveScreen = null;
        _saveView.Close();
        _loadingFrames = -1;
        if (_saveFromMenu)
            _player?.SaveScreenClosed(screen.Screen.Success);   // the game menu back, or closed after a save
        _saveFromMenu = false;
    }

    /// <summary>
    /// Each frame: the save/load screen the player's game menu asks for
    /// opened (stage 6a item 3; one that can't open said, the menu back),
    /// the screen closed if the game menu has gone under it (what it was
    /// opened from gone), and the player's "Really Quit?" answered Yes:
    /// the game ends as quitting does (until the main menu, item 5): the
    /// host's autosave saved and the guests let go ("The host closed the
    /// game."), a guest's a disconnect.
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
            Finish(0);
        }
    }

    /// <summary>
    /// Each frame: a load's "Loading . . ." taken down, --save-screen's screen
    /// opened, and --save-screen-keys' keys given to the screen up, however
    /// it was opened (the game menu's too), one a frame.
    /// </summary>
    private void FollowSaveScreen()
    {
        if (_saveScreen is { } up && _host is not null && _saveView.Strings is { } gs)
            up.Game = SaveScreenGameNow(gs);
        if (_saveScreen is { } screen && _loadingFrames >= 0 && --_loadingFrames < 0)
        {
            // Loading into the running game is item 4's: back to the list, as UQM's after a load that fails.
            screen.Loaded(false);
            SetStatus("Loading a save into the running game comes with stage 6a item 4.");
            _saveView.Paint();
            return;
        }
        if (_options.SaveScreen is not { } script || _host is null)
            return;
        if (!_saveScriptOpened && script.Saving is bool saving)
        {
            if (_frames >= script.Frame)
            {
                _saveScriptOpened = true;
                if (!OpenSaveScreen(saving))
                    Log("--save-screen: the screen couldn't open (no content?)");
            }
            return;
        }
        if (_saveScreen is null || _saveOpenedAt == _frames || _loadingFrames >= 0 || _saveScriptStep >= script.Steps.Count)
            return;
        var (key, typed) = script.Steps[_saveScriptStep++];
        SaveScreenPress(key, typed);
    }

    private readonly SaveScreenKeys _saveKeys = new();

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
