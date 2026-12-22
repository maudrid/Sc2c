// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (gameopt.c SettingsMenu, DoSettings and
// FeedbackSetting; menu.c DoMenuChooser, NextMenuState and
// PreviousMenuState for PM_SOUND_ON .. PM_EXIT_SETTINGS), Copyright Paul
// Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.Systems;

/// <summary>
/// The in-game Settings' entries, in UQM's order (PM_SOUND_ON's, without
/// Cyborg: the port has no computer-flown flagship).
/// </summary>
public enum SettingsItem { Sound, Music, ChangeCaptain, ChangeShip, Exit }

/// <summary>What a key did on the in-game Settings.</summary>
public enum SettingsOutcome
{
    /// <summary>Nothing (a key the menu ignores).</summary>
    None,
    /// <summary>The cursor moved.</summary>
    Moved,
    /// <summary>Cancel, or Exit chosen: back to the game menu (DoGameOptions, its cursor on Settings).</summary>
    Closed,
    /// <summary>Sound chosen: turned off, or on again (ToggleSoundEffect).</summary>
    ToggleSound,
    /// <summary>Music chosen: turned off, or on again (ToggleMusic).</summary>
    ToggleMusic,
    /// <summary>Change Captain chosen: the captain's name is typed (NameCaptainOrShip (TRUE)).</summary>
    NameCaptain,
    /// <summary>Change Ship chosen: the flagship's name is typed (NameCaptainOrShip (FALSE)).</summary>
    NameShip,
}

/// <summary>
/// The in-game Settings (stage 6a item 8): UQM's <c>SettingsMenu</c> and
/// <c>DoSettings</c> (gameopt.c) without their drawing, over the entries
/// shown: Sound and Music (stage 6c item 9), Change Captain, Change Ship and
/// Exit (no Cyborg). It opens on Sound; Up and Left one back, Down and Right
/// one on, round the entries shown (DoMenuChooser's NextMenuState and
/// PreviousMenuState for PM_SOUND_ON); Cancel, or Select on Exit, goes back
/// to the game menu; Select on Sound or Music turns it off or on, the cursor
/// staying; on Change Captain or Change Ship it names it. Each player's own.
/// </summary>
public sealed class SettingsMenu
{
    /// <summary>The entries shown, in order.</summary>
    public static readonly IReadOnlyList<SettingsItem> Shown =
        new[] { SettingsItem.Sound, SettingsItem.Music, SettingsItem.ChangeCaptain, SettingsItem.ChangeShip, SettingsItem.Exit };

    /// <summary>The entry lit (MenuState.CurState): the first shown as it opens.</summary>
    public SettingsItem Selected { get; private set; } = Shown[0];

    /// <summary>
    /// Whether the status message is "Enter name" (FeedbackSetting's
    /// NAMING_STRING_BASE + 0 while Change Captain or Change Ship is lit;
    /// none on Exit).
    /// </summary>
    public bool SaysEnterName => Selected is SettingsItem.ChangeCaptain or SettingsItem.ChangeShip;

    /// <summary>One key.</summary>
    public SettingsOutcome Press(MenuKey key)
    {
        int at = IndexOf(Selected);
        switch (key)
        {
            case MenuKey.Cancel:
            case MenuKey.Select when Selected == SettingsItem.Exit:
                return SettingsOutcome.Closed;
            case MenuKey.Select:
                return Selected switch
                {
                    SettingsItem.Sound => SettingsOutcome.ToggleSound,
                    SettingsItem.Music => SettingsOutcome.ToggleMusic,
                    SettingsItem.ChangeCaptain => SettingsOutcome.NameCaptain,
                    _ => SettingsOutcome.NameShip,
                };
            case MenuKey.Up:
            case MenuKey.Left:
                Selected = Shown[(at + Shown.Count - 1) % Shown.Count];
                return SettingsOutcome.Moved;
            case MenuKey.Down:
            case MenuKey.Right:
                Selected = Shown[(at + 1) % Shown.Count];
                return SettingsOutcome.Moved;
        }
        return SettingsOutcome.None;   // PageUp and PageDown: DoMenuChooser has none
    }

    private static int IndexOf(SettingsItem item)
    {
        for (int i = 0; i < Shown.Count; ++i)
            if (Shown[i] == item)
                return i;
        return 0;
    }
}
