// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The game menu and "Really Quit?" (stage 6a item 3), over every view:
/// the game menu as UQM's PC menu box (<see cref="OrbitScreenText.GameMenu"/>:
/// DoGameOptions' DrawMenuStateStrings (PM_SAVE_GAME, ...)) where the menu
/// it was opened from is drawn (the hyperspace, system and orbit menus' place
/// in the status column at the left, or the starbase screen's own status
/// area), hidden while the save/load screen it opened is up; "Really Quit?"
/// (<see cref="OrbitScreenText.ConfirmQuit"/>) in the middle of UQM's
/// screen, over the space window or the starbase's and the battle's whole
/// screens. The in-game Settings (stage 6a item 8) in the menu's place
/// while they're up (<see cref="OrbitScreenText.SettingsMenu"/>), and the
/// name being typed in the status area's captain's or flagship's box
/// (<see cref="OrbitScreenText.NameEntry"/>) where the port draws that
/// status area: the starbase's (elsewhere the status lines say it). Its
/// words and keys are in the status lines.
/// </summary>
public partial class GameMenuView : Control
{
    private DrawnMenu? _menu, _quit, _name;
    private Vector2 _menuAt, _quitAt;
    private float _menuScale, _quitScale;

    public GameMenuView()
    {
        ClipContents = false;
        TextureFilter = TextureFilterEnum.Nearest;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>UQM's words and fonts for the menus (set once the content is open).</summary>
    public OrbitScreenText? Text { get; set; }

    /// <summary>
    /// Shows the player's game menu and "Really Quit?" as they stand:
    /// the menu's status area origin and scale on the window
    /// (<paramref name="statusAt"/>), and UQM's whole screen's
    /// (<paramref name="screenAt"/>). Whether anything is shown.
    /// </summary>
    public bool Show(PlayerSession player, (Vector2 At, float Scale) statusAt, (Vector2 At, float Scale) screenAt)
    {
        _menu = Text is null || player.GameMenu is not { } menu || player.SaveScreenUp ? null
            : player.Settings is { } settings ? Text.SettingsMenu(settings.Selected) : Text.GameMenu(menu.Selected);
        _name = Text is not null && player.NameEntry is { } entry && player.Screen == PlayerScreen.Starbase
            ? Text.NameEntry(player.NamingCaptain, entry.Text, entry.Cursor, entry.JoystickMode) : null;
        _quit = Text is not null && player.QuitBox is { } box ? Text.ConfirmQuit(box.Yes) : null;
        (_menuAt, _menuScale) = statusAt;
        (_quitAt, _quitScale) = screenAt;
        QueueRedraw();
        return _menu is not null || _quit is not null;
    }

    public override void _Draw()
    {
        if (_menu is { } menu)
            UqmText.Draw(this, menu, _menuAt, _menuScale);
        if (_name is { } name)
            UqmText.Draw(this, name, _menuAt, _menuScale);
        if (_quit is { } quit)
            UqmText.Draw(this, quit, _quitAt, _quitScale);
    }
}
