// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Linq;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The game menu and "Really Quit?" (stage 6a item 3), over every view:
/// the game menu as UQM's PC menu box (<see cref="OrbitScreenText.GameMenu"/>:
/// DoGameOptions' DrawMenuStateStrings (PM_SAVE_GAME, ...)) where the menu
/// it was opened from is drawn (the status area), hidden while the save/load screen it opened is up; "Really Quit?"
/// (<see cref="OrbitScreenText.ConfirmQuit"/>) in the middle of UQM's
/// screen. The in-game Settings (stage 6a item 8) in the menu's place
/// while they're up (<see cref="OrbitScreenText.SettingsMenu"/>), and the
/// name being typed in the status area's captain's or flagship's box
/// (<see cref="OrbitScreenText.NameEntry"/>), with what the Settings say
/// (DrawStatusMessage: "Sound ON", "Enter name") in its message box. And
/// the encounter screen's menu (<see cref="OrbitScreenText.EncounterMenu"/>)
/// in the same place while it's offered. And the menu of what's where the
/// ship stopped at a wreck (<see cref="OrbitScreenText.PlaceBox"/>) over the
/// space window.
/// </summary>
public partial class GameMenuView : Control
{
    private DrawnMenu? _menu, _quit, _name, _said, _place;

    public GameMenuView()
    {
        ClipContents = false;
        TextureFilter = TextureFilterEnum.Nearest;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>UQM's words and fonts for the menus (set once the content is open).</summary>
    public OrbitScreenText? Text { get; set; }

    /// <summary>
    /// Shows the player's game menu (or the encounter's) and "Really
    /// Quit?" as they stand: whether anything is shown.
    /// </summary>
    public bool Show(PlayerSession player)
    {
        _menu = Text is null || player.SaveScreenUp ? null
            : player.GameMenu is not { } menu ? player.EncounterMenu is { } met ? Text.EncounterMenu(met.Entries, met.Selected) : null
            : player.Settings is { } settings ? Text.SettingsMenu(settings.Selected) : Text.GameMenu(menu.Selected);
        _name = Text is not null && player.NameEntry is { } entry
            ? Text.NameEntry(player.NamingCaptain, entry.Text, entry.Cursor, entry.JoystickMode) : null;
        _quit = Text is not null && player.QuitBox is { } box ? Text.ConfirmQuit(box.Yes) : null;
        _said = _menu is not null && player.Settings is not null && player.SettingsFeedback is { } said ? Text!.StatusMessage(said) : null;
        _place = Text is not null && player.Place is { } place && player.Rescue is null
            ? Text.PlaceBox(PlayerSession.PlaceTitle, place.Rows(player.Snapshot).Select(player.PlaceWords).ToList(), place.Selected) : null;
        QueueRedraw();
        return _menu is not null || _quit is not null || _place is not null;
    }

    public override void _Draw()
    {
        if (_place is { } place)
            UqmText.Draw(this, place, SisScreen.SpaceAt, SisScreen.Scale);
        if (_menu is { } menu)
            UqmText.Draw(this, menu, SisScreen.StatusAt, SisScreen.Scale);
        if (_said is { } said)
            UqmText.Draw(this, said, SisScreen.StatusAt, SisScreen.Scale);
        if (_name is { } name)
            UqmText.Draw(this, name, SisScreen.StatusAt, SisScreen.Scale);
        if (_quit is { } quit)
            UqmText.Draw(this, quit, SisScreen.ScreenAt, SisScreen.Scale);
    }
}
