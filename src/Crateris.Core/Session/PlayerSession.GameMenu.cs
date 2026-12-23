// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (gameopt.c DoGameOptions and
// GameOptions; confirm.c DoConfirmExit; hyper.c DoHyperspaceMenu,
// planets/solarsys.c DoSolarSysMenu, planets/planets.c DoPlanetOrbit,
// encount.c DoSelectAction, outfit.c DoOutfit and shipyard.c DoShipyard,
// which open it), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
// 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Starbase;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>The game menu and "Really Quit?" (stage 6a item 3), the local player's own.</summary>
public sealed partial class PlayerSession
{
    /// <summary>
    /// The game menu while it's up (stage 6a item 3: <see cref="Systems.GameMenu"/>),
    /// opened from the hyperspace, system or orbit menu's Game menu, the
    /// host's encounter screen's third entry, or outfitting's or the
    /// shipyard's Save/Load at the starbase; null otherwise. It takes the
    /// menu keys; the menu or screen it was opened from is under it, and
    /// it closes with it (the ship leaving flight, orbit, the meeting or
    /// the starbase). While it's up the ship gets no keys.
    /// </summary>
    public GameMenu? GameMenu { get; private set; }

    /// <summary>What the game menu last said (a guest's refusal).</summary>
    public string GameMenuMessage { get; private set; } = "";

    /// <summary>
    /// "Really Quit?" while it's up (<see cref="QuitConfirm"/>): asked by
    /// the game menu's Quit, or by F10 anywhere (<see cref="AskQuit"/>).
    /// It takes every menu key first.
    /// </summary>
    public QuitConfirm? QuitBox { get; private set; }

    /// <summary>
    /// Whether the save/load screen the game menu opened is up (the game's
    /// to show: <see cref="TakeSaveScreen"/>, closed by <see cref="SaveScreenClosed"/>):
    /// the game menu takes no keys meanwhile.
    /// </summary>
    public bool SaveScreenUp { get; private set; }

    /// <summary>
    /// How many guests are in the game (one watching their intro counts),
    /// set by the host's game for a --script's guests:N steps. None if not set.
    /// </summary>
    public Func<int>? GuestCount
    {
        get => _guestCount;
        set
        {
            _guestCount = value;
            if (_script is not null)
                _script.Guests = value;
        }
    }

    private Func<int>? _guestCount;

    /// <summary>
    /// Whether the host's world is held for this solo host's game menu (set
    /// by the host's game from <see cref="HostSession.MenuHeld"/>): the
    /// status says the game waits, not that it's paused.
    /// </summary>
    public bool WorldHeldForMenu { get; set; }

    /// <summary>
    /// Whether the game menu (with the save/load screen it opened) or
    /// "Really Quit?" is up: what holds a solo host's world
    /// (<see cref="HostSession.MenuHold"/>). A save/load screen opened by
    /// the testing option --save-screen doesn't count.
    /// </summary>
    public bool HoldsWorld => GameMenu is not null || QuitBox is not null;

    private bool? _saveScreenAsked;
    private bool _saveScreenSaving;   // the save/load screen up is the Save screen
    private PlayerScreen _gameMenuOver;   // the screen the game menu was opened over
    private bool _quitChosen;

    /// <summary>Opens the game menu over what it's opened from (GameOptions: the cursor on Save).</summary>
    private void OpenGameMenu(GameMenuFrom from)
    {
        if (GameMenu is not null || Me is null)
            return;
        GameMenu = new GameMenu(Me.IsHost, from);
        _gameMenuOver = Screen;
        GameMenuMessage = "";
        Log($"The game menu, from {FromWords(from)}");
    }

    private static string FromWords(GameMenuFrom from) => from switch
    {
        GameMenuFrom.Hyperspace => "the hyperspace menu",
        GameMenuFrom.System => "the system menu",
        GameMenuFrom.Orbit => "the orbit menu",
        GameMenuFrom.Encounter => "the encounter screen",
        _ => "the starbase",
    };

    private void CloseGameMenu(string why)
    {
        if (GameMenu is null)
            return;
        GameMenu = null;
        GameMenuMessage = "";
        CloseSettings();   // the Settings and the name typed go with it (stage 6a item 8)
        SaveScreenUp = false;
        _saveScreenAsked = null;
        if (QuitBox is { FromGameMenu: true })
            QuitBox = null;   // its "Really Quit?" goes with it (F10's stays)
        Log($"The game menu closed{why}");
    }

    // A key for the game menu (DoGameOptions): none while the save/load screen it opened is up; the Settings' and the
    // name's while they're up (stage 6a item 8); a held Select's or Cancel's repeats do nothing (one press, one choice).
    private void PressGameMenu(GameMenu menu, MenuKey key, bool repeat)
    {
        if (NameEntry is not null)
        {
            PressNameMenuKey(key, repeat);
            return;
        }
        if (Settings is { } settings)
        {
            PressSettings(settings, key, repeat);
            return;
        }
        if (SaveScreenUp || repeat && key is MenuKey.Select or MenuKey.Cancel)
            return;
        Sound(MenuPair.Menu.Of(key));   // GameOptions'
        var item = menu.Selected;
        var outcome = menu.Press(key);
        if (outcome == GameMenuOutcome.HostOnly)
            Sound(MenuSound.Failure);
        GameMenuMessage = outcome switch
        {
            GameMenuOutcome.HostOnly => item == GameMenuItem.Save ? "Only the host saves the game." : "Only the host loads a game.",
            GameMenuOutcome.None => GameMenuMessage,
            _ => "",
        };
        switch (outcome)
        {
            case GameMenuOutcome.Closed:
                CloseGameMenu("");
                break;
            case GameMenuOutcome.Save:
            case GameMenuOutcome.Load:
                _saveScreenAsked = _saveScreenSaving = outcome == GameMenuOutcome.Save;
                SaveScreenUp = true;
                Log($"Game menu: {item}");
                break;
            case GameMenuOutcome.AskQuit:
                QuitBox = new QuitConfirm(fromGameMenu: true);
                Log("Really Quit?");
                break;
            case GameMenuOutcome.Settings:
                OpenSettings();
                break;
            case GameMenuOutcome.HostOnly:
                Log($"Game menu: {item}: {GameMenuMessage}");
                break;
        }
    }

    /// <summary>
    /// F10 (the stage 6 plan's rule 5, as UQM's abort key): "Really Quit?"
    /// over whatever is up, for anyone, No lit. False if it's up already.
    /// </summary>
    public bool AskQuit()
    {
        if (QuitBox is not null)
            return false;
        QuitBox = new QuitConfirm(fromGameMenu: false);
        Log("Really Quit? (F10)");
        return true;
    }

    // A key for "Really Quit?" (DoConfirmExit): Left and Right light the other answer; Select gives the one lit, Cancel
    // No; a held key's Select or Cancel repeats do nothing. No goes back to what was under it (the game menu, on Quit).
    private void PressQuit(QuitConfirm box, MenuKey key, bool repeat)
    {
        if (repeat && key is MenuKey.Select or MenuKey.Cancel)
            return;
        Sound(MenuPair.Confirm.Of(key));   // DoConfirmExit plays its own: either answer selected, the other lit
        switch (box.Press(key))
        {
            case QuitOutcome.Yes:
                QuitBox = null;
                _quitChosen = true;
                Log("Really Quit? Yes: the game ends");
                break;
            case QuitOutcome.No:
                QuitBox = null;
                Log("Really Quit? No");
                break;
        }
    }

    /// <summary>Whether the player has answered Yes to "Really Quit?" since last asked: the game ends, back at the main menu (stage 6a item 5).</summary>
    public bool TakeQuit()
    {
        bool quit = _quitChosen;
        _quitChosen = false;
        return quit;
    }

    /// <summary>The save/load screen the game menu asks to open, once: true the Save screen, false the Load screen; null if none.</summary>
    public bool? TakeSaveScreen()
    {
        var asked = _saveScreenAsked;
        _saveScreenAsked = null;
        return asked;
    }

    /// <summary>
    /// The save/load screen the game menu opened has closed: with a save
    /// made or a game loaded (<paramref name="success"/>) the game menu
    /// closes too, back to what it was opened from (DoGameOptions after
    /// PickGame's success); given up, the game menu is back, its cursor
    /// where it was. A screen that couldn't open counts as given up.
    /// </summary>
    public void SaveScreenClosed(bool success)
    {
        if (!SaveScreenUp)
            return;
        SaveScreenUp = false;
        _saveScreenAsked = null;
        if (success)
            CloseGameMenu(_saveScreenSaving ? ", the game saved" : ", the game loaded");
    }

    // Keeps the game menu while what it was opened from is up (UQM's holds its world still, so it never sees it go):
    // closed as the player's screen changes from the one it was opened over (a talk shown to everyone, a battle), a
    // rescue is offered, the ship leaves flight or orbit, its meeting's encounter screen goes or is chosen on, it leaves
    // the starbase's outfitting or shipyard, or the game ends; the save/load screen and "Really Quit?" it opened with it.
    private void UpdateGameMenu()
    {
        if (GameMenu is not { } menu)
            return;
        bool still = !GameOver && Me is not null && Screen == _gameMenuOver && Rescue is null && menu.From switch
        {
            GameMenuFrom.Hyperspace or GameMenuFrom.System => FlightMenu is not null,
            GameMenuFrom.Orbit => OrbitMenu is not null && Me.Activity == Activity.Orbit,
            GameMenuFrom.Encounter => Meeting is { OffersChoice: true } && !StoryPaused,   // (no choice is made under it)
            _ => Me.Activity == Activity.Starbase && Starbase is { Screen: StarbaseScreen.Outfit or StarbaseScreen.Shipyard },
        };
        if (!still)
            CloseGameMenu(": what it was opened from has gone");
    }

    /// <summary>The game menu and "Really Quit?" in words, for the status lines.</summary>
    private IEnumerable<string> GameMenuLines()
    {
        if (WorldHeldForMenu)
            yield return WorldHeldLine;
        if (QuitBox is { } box)
        {
            yield return box.Yes ? "Really Quit?   > Yes <   No" : "Really Quit?   Yes   > No <";
            yield return "Left, right: choose; Enter: answer; Esc: no";
            yield break;
        }
        if (GameMenu is not { } menu)
            yield break;
        if (SaveScreenUp)
            yield break;   // the save/load screen says its own
        if (Settings is not null)
        {
            foreach (var line in SettingsLines())
                yield return line;   // the Settings over the menu (stage 6a item 8)
            yield break;
        }
        yield return "The game menu: " + string.Join("  ", Systems.GameMenu.Items.Select(i =>
            i == menu.Selected ? $"> {GameMenuLabel(i)} <" : GameMenuLabel(i)));
        yield return "Arrows: choose; Enter: select; Esc: back";
        if (GameMenuMessage != "")
            yield return GameMenuMessage;
    }

    private const string WorldHeldLine = "The game waits while you have the game menu or \"Really Quit?\" up.";

    /// <summary>The engine's own label for a game menu entry, in messages.</summary>
    public static string GameMenuLabel(GameMenuItem item) => item switch
    {
        GameMenuItem.Save => "Save",
        GameMenuItem.Load => "Load",
        GameMenuItem.Quit => "Quit",
        GameMenuItem.Settings => "Settings",
        _ => "Exit",
    };
}
