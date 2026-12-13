// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (gameopt.c DoGameOptions and
// GameOptions; confirm.c DoConfirmExit; menu.c DoMenuChooser,
// NextMenuState and PreviousMenuState), Copyright Paul Reiche, Fred Ford
// and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.Systems;

/// <summary>The game menu's entries (PM_SAVE_GAME .. PM_EXIT_GAME_MENU, in menustat.h's order).</summary>
public enum GameMenuItem { Save, Load, Quit, Settings, Exit }

/// <summary>Where the game menu was opened from (stage 6a item 3): UQM's five ways to <c>GameOptions</c>.</summary>
public enum GameMenuFrom { Hyperspace, System, Orbit, Encounter, Starbase }

/// <summary>What a key did on the game menu.</summary>
public enum GameMenuOutcome
{
    /// <summary>Nothing (a key the menu ignores).</summary>
    None,
    /// <summary>The cursor moved.</summary>
    Moved,
    /// <summary>Cancel, or Exit chosen: the menu closes, back to the menu or screen it was opened from.</summary>
    Closed,
    /// <summary>Save chosen by the host: the Save screen opens (PickGame (TRUE, FALSE)).</summary>
    Save,
    /// <summary>Load chosen by the host with no guest present: the Load screen opens (PickGame (FALSE, FALSE)).</summary>
    Load,
    /// <summary>Save or Load chosen by a guest: refused, only the host saves and loads (the stage 6 plan's rule 1).</summary>
    HostOnly,
    /// <summary>Load chosen by the host with guests present: loading into a session with guests is item 4's.</summary>
    LoadLater,
    /// <summary>Settings chosen: the in-game Settings come later (item 8).</summary>
    SettingsLater,
    /// <summary>Quit chosen: "Really Quit?" (<see cref="QuitConfirm"/>) opens over the menu.</summary>
    AskQuit,
}

/// <summary>
/// The game menu (stage 6a item 3): UQM's <c>DoGameOptions</c> (gameopt.c)
/// without its drawing: Save, Load, Quit, Settings and Exit, the cursor on
/// Save as it opens; Up and Left one back, Down and Right one on, round the
/// five (DoMenuChooser's NextMenuState and PreviousMenuState for
/// PM_SAVE_GAME); Cancel, or Select on Exit, closes it; Select on Save or
/// Load opens the save/load screen (the host's alone: a guest is refused
/// in words, the stage 6 plan's rule 1, and the host's Load waits for item
/// 4 while guests are present); Quit asks "Really Quit?"
/// (<see cref="QuitConfirm"/>); Settings comes later (item 8). Each
/// player's own; what it holds of the world is the session's (rule 6).
/// </summary>
public sealed class GameMenu
{
    /// <summary>The entries, in order.</summary>
    public static readonly IReadOnlyList<GameMenuItem> Items =
        new[] { GameMenuItem.Save, GameMenuItem.Load, GameMenuItem.Quit, GameMenuItem.Settings, GameMenuItem.Exit };

    /// <param name="host">Whether the player is the host (Save and Load are theirs alone).</param>
    /// <param name="from">Where it was opened from.</param>
    public GameMenu(bool host, GameMenuFrom from) => (Host, From) = (host, from);

    /// <summary>Whether the player is the host.</summary>
    public bool Host { get; }

    /// <summary>Where it was opened from (and goes back to).</summary>
    public GameMenuFrom From { get; }

    /// <summary>The entry lit (MenuState.CurState, SAVE_GAME as it opens).</summary>
    public GameMenuItem Selected { get; private set; } = GameMenuItem.Save;

    /// <summary>
    /// One key. <paramref name="guestsPresent"/>: whether any guest is in
    /// the game (one watching their intro counts), for the host's Load.
    /// </summary>
    public GameMenuOutcome Press(MenuKey key, bool guestsPresent = false)
    {
        switch (key)
        {
            case MenuKey.Cancel:
            case MenuKey.Select when Selected == GameMenuItem.Exit:
                return GameMenuOutcome.Closed;
            case MenuKey.Select:
                return Selected switch
                {
                    GameMenuItem.Save => Host ? GameMenuOutcome.Save : GameMenuOutcome.HostOnly,
                    GameMenuItem.Load => !Host ? GameMenuOutcome.HostOnly : guestsPresent ? GameMenuOutcome.LoadLater : GameMenuOutcome.Load,
                    GameMenuItem.Quit => GameMenuOutcome.AskQuit,
                    _ => GameMenuOutcome.SettingsLater,
                };
            case MenuKey.Up:
            case MenuKey.Left:
                Selected = (GameMenuItem)(((int)Selected + Items.Count - 1) % Items.Count);
                return GameMenuOutcome.Moved;
            case MenuKey.Down:
            case MenuKey.Right:
                Selected = (GameMenuItem)(((int)Selected + 1) % Items.Count);
                return GameMenuOutcome.Moved;
        }
        return GameMenuOutcome.None;   // PageUp and PageDown: DoMenuChooser has none
    }
}

/// <summary>What a key did to "Really Quit?".</summary>
public enum QuitOutcome { None, Moved, Yes, No }

/// <summary>
/// "Really Quit?" (confirm.c's <c>DoConfirmExit</c>): No lit as it opens;
/// Left or Right lights the other answer; Select gives the answer lit,
/// Cancel No. Up, Down and the page keys do nothing. Asked by the game
/// menu's Quit, or by F10 anywhere (the stage 6 plan's rule 5).
/// </summary>
public sealed class QuitConfirm
{
    /// <param name="fromGameMenu">Whether the game menu's Quit asked it (No goes back to the menu), not F10.</param>
    public QuitConfirm(bool fromGameMenu) => FromGameMenu = fromGameMenu;

    /// <summary>Whether the game menu's Quit asked it, not F10.</summary>
    public bool FromGameMenu { get; }

    /// <summary>Whether Yes is lit (the answer Select gives); No as it opens.</summary>
    public bool Yes { get; private set; }

    /// <summary>One key.</summary>
    public QuitOutcome Press(MenuKey key)
    {
        switch (key)
        {
            case MenuKey.Select:
                return Yes ? QuitOutcome.Yes : QuitOutcome.No;
            case MenuKey.Cancel:
                return QuitOutcome.No;
            case MenuKey.Left:
            case MenuKey.Right:
                Yes = !Yes;
                return QuitOutcome.Moved;
        }
        return QuitOutcome.None;
    }
}
