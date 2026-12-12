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
/// rule 1), over the space window, opened for now by the testing entry
/// (--save-screen; the game menu, item 3, will open it). Saving writes the
/// host's game to the slot picked (<see cref="SaveSlots"/>); loading a save
/// into the running game comes with item 4, so a load picked shows
/// "Loading . . ." and goes back to the list, saying so. The game runs on
/// meanwhile (the solo host's hold is item 3's); the host's ship takes no
/// keys while the screen is up.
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
    private bool OpenSaveScreen(bool saving)
    {
        if (_host is null || _player is null || _saveScreen is not null || _saveView.NewCanvas() is not { } canvas
                || _saveView.Strings is not { } strings)
            return false;
        var autosaves = saving ? Array.Empty<SaveSummary>() : _saves.ListAutosaves().Select(a => a.Summary).ToArray();
        var model = new SaveScreen(saving, _lastSaveSlot, _saves.ListSlots(), autosaves, _saveView.Joystick);
        var clock = _host.World.Clock;
        int bomb = _host.World.Story?.Get("CHMMR_BOMB_STATE") ?? 0;
        var game = new SaveScreenGame(clock.Year, clock.Month, clock.Day,
            _player.Screen == PlayerScreen.Starbase ? StatusMessageMode.ResourceUnits : StatusMessageMode.Date, bomb,
            ShipNames.FlagshipDefault(strings), ShipNames.CommanderDefault(strings));
        _saveScreen = new SaveScreenDrawing(canvas, model, game, i => strings[i], _saveView.Font, SummaryPlace, YardRace,
            race => _systems.StoryRules?.RaceIndex(race) ?? -1,
            () => (_saves.ListSlots(), saving ? Array.Empty<SaveSummary>() : _saves.ListAutosaves().Select(a => a.Summary).ToArray()));
        _saveScreen.Open();
        _saveView.Open(_saveScreen);
        Log($"The {(saving ? "Save" : "Load")} screen opened on {Pick(model.Cursor)}");
        return true;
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
        if (_savesNothing)
        {
            error = "a testing start saves only to a --saves folder or a --save file";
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
    }

    /// <summary>Each frame: a load's "Loading . . ." taken down, and --save-screen's screen opened and given its keys.</summary>
    private void FollowSaveScreen()
    {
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
        if (!_saveScriptOpened)
        {
            if (_frames >= script.Frame)
            {
                _saveScriptOpened = true;
                if (!OpenSaveScreen(script.Saving))
                    Log("--save-screen: the screen couldn't open (no content?)");
            }
            return;
        }
        if (_saveScreen is null || _loadingFrames >= 0 || _saveScriptStep >= script.Steps.Count)
            return;
        var (key, typed) = script.Steps[_saveScriptStep++];
        SaveScreenPress(key, typed);
    }

    /// <summary>
    /// A key going down while the screen is up: the list's keys as the
    /// game's menus take them (Enter and Space select, Esc and Backspace
    /// leave), the naming's as a line's (characters typed, Space too;
    /// Backspace, Delete, Home, End, the arrows; Enter keeps the name, Esc
    /// gives it up; Up, Down, PageUp and PageDown the joystick alphabet's).
    /// </summary>
    private void SaveScreenKey(InputEventKey k)
    {
        var state = _saveScreen?.Screen.State;
        bool naming = state == SaveScreenState.Naming;
        SaveKey? key = k.Keycode switch
        {
            Key.Up => SaveKey.Up,
            Key.Down => SaveKey.Down,
            Key.Left => SaveKey.Left,
            Key.Right => SaveKey.Right,
            Key.Pageup => SaveKey.PageUp,
            Key.Pagedown => SaveKey.PageDown,
            Key.Enter or Key.KpEnter => SaveKey.Select,
            Key.Escape => SaveKey.Escape,
            Key.Home => SaveKey.Home,
            Key.End => SaveKey.End,
            Key.Delete => SaveKey.Delete,
            Key.Backspace => naming ? SaveKey.Backspace : SaveKey.Cancel,
            Key.Space when !naming => SaveKey.Select,
            _ => null,
        };
        // Characters for the name; and the save problem's message takes any key at all.
        string? typed = (naming || state == SaveScreenState.Problem) && key is null && k.Unicode >= 0x20
            && System.Text.Rune.IsValid((int)k.Unicode) ? char.ConvertFromUtf32((int)k.Unicode) : null;
        if (key is null && typed is null)
            return;
        // A held key's repeats move and type, as UQM's menus repeat; Select and Escape only once.
        if (k.Echo && key is SaveKey.Select or SaveKey.Escape or SaveKey.Cancel)
            return;
        SaveScreenPress(key, typed);
    }
}
