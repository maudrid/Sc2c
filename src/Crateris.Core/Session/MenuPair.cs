// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/sounds.c SetMenuSounds;
// src/uqm/gameinp.c DoInput and MenuKeysToSoundFlags; and each screen's
// own SetMenuSounds), Copyright Paul Reiche, Fred Ford and Toys for Bob,
// Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>
/// The pair of menu sounds in force (stage 6c item 7: UQM's SetMenuSounds):
/// the keys that sound "move" and those that sound "success". DoInput plays
/// them as a key pulses (a held key's repeats too), before the screen does
/// anything with it, so by the pair as it was before the key, and whether
/// or not the key does anything there; what the screen plays itself then
/// (a failure, a device invoked) takes its place, on the same channel.
/// </summary>
public readonly record struct MenuPair(MenuKeys Move, MenuKeys Success)
{
    private const MenuKeys Arrows = MenuKeys.Up | MenuKeys.Down | MenuKeys.Left | MenuKeys.Right,
        Pages = MenuKeys.PageUp | MenuKeys.PageDown;

    /// <summary>MENU_SOUND_NONE, MENU_SOUND_NONE: a flight, a surface, a talk's lines, a popup, the title, the credits.</summary>
    public static readonly MenuPair None = default;

    /// <summary>MENU_SOUND_ARROWS, MENU_SOUND_SELECT: most menus.</summary>
    public static readonly MenuPair Menu = new(Arrows, MenuKeys.Select);

    /// <summary>The Devices list's (devices.c): the page keys move too. The port's own giving and rescue screens' as well, whose page keys do.</summary>
    public static readonly MenuPair List = new(Arrows | Pages, MenuKeys.Select);

    /// <summary>The save/load list's, and a save's name's typed in it, until a naming has ended there (gameopt.c): select sounds by what it does.</summary>
    public static readonly MenuPair SaveList = new(Arrows | Pages, MenuKeys.None);

    /// <summary>The main menu's (restart.c) and a talk's replies' (comm.c): only up and down move.</summary>
    public static readonly MenuPair Vertical = new(MenuKeys.Up | MenuKeys.Down, MenuKeys.Select);

    /// <summary>A ship's crew being changed (shipyard.c, roster.c): cancel ends it as select does.</summary>
    public static readonly MenuPair Crew = new(MenuKeys.Up | MenuKeys.Down, MenuKeys.Select | MenuKeys.Cancel);

    /// <summary>The fuel being bought or sold (outfit.c).</summary>
    public static readonly MenuPair Fuel = new(MenuKeys.Up | MenuKeys.Down | Pages, MenuKeys.Select | MenuKeys.Cancel);

    /// <summary>A landing site being picked (scan.c), Setup's text entries (setupmenu.c): select alone.</summary>
    public static readonly MenuPair SelectOnly = new(MenuKeys.None, MenuKeys.Select);

    /// <summary>"Really Quit?" (confirm.c, which plays its own): left and right move, select answers.</summary>
    public static readonly MenuPair Confirm = new(MenuKeys.Left | MenuKeys.Right, MenuKeys.Select);

    /// <summary>The melee's fleets' grid (melee.c DoEdit), and a team's name typed in it: Delete, which empties a slot, sounds as select does.</summary>
    public static readonly MenuPair MeleeGrid = new(Arrows, MenuKeys.Select | MenuKeys.Delete);

    /// <summary>The melee's list of teams (loadmele.c DoLoadTeam).</summary>
    public static readonly MenuPair MeleeLoad = new(MenuKeys.Up | MenuKeys.Down | Pages, MenuKeys.Select);

    /// <summary>
    /// DoInput's sound for the keys pulsing: "success" if one of the success
    /// keys does, else "move" if one of the move keys does, else none. The
    /// keys sound as MenuKeysToSoundFlags groups them (Backspace as Delete;
    /// zoom, search and next none).
    /// </summary>
    public MenuSound? Of(MenuKeys pulsed)
    {
        var keys = SoundKeys(pulsed);
        if ((keys & (SoundKeys(Move) | SoundKeys(Success))) == 0)
            return null;
        return (keys & SoundKeys(Success)) != 0 ? MenuSound.Success : MenuSound.Move;
    }

    /// <summary>The sound of one of the port's menu keys.</summary>
    public MenuSound? Of(MenuKey key) => Of(key switch
    {
        MenuKey.Up => MenuKeys.Up,
        MenuKey.Down => MenuKeys.Down,
        MenuKey.Left => MenuKeys.Left,
        MenuKey.Right => MenuKeys.Right,
        MenuKey.Select => MenuKeys.Select,
        MenuKey.Cancel => MenuKeys.Cancel,
        MenuKey.PageUp => MenuKeys.PageUp,
        MenuKey.PageDown => MenuKeys.PageDown,
        _ => MenuKeys.None,
    });

    /// <summary>The sound of a text entry's key (none for a character typed).</summary>
    public MenuSound? Of(TextKey? key) => Of(key switch
    {
        TextKey.Up => MenuKeys.Up,
        TextKey.Down => MenuKeys.Down,
        TextKey.Left => MenuKeys.Left,
        TextKey.Right => MenuKeys.Right,
        TextKey.Select => MenuKeys.Select,
        TextKey.Cancel => MenuKeys.Cancel,
        TextKey.PageUp => MenuKeys.PageUp,
        TextKey.PageDown => MenuKeys.PageDown,
        TextKey.Delete => MenuKeys.Delete,
        TextKey.Backspace => MenuKeys.Backspace,
        _ => MenuKeys.None,
    });

    // MENU_SOUND_FLAGS: the keys that have a sound flag.
    private static MenuKeys SoundKeys(MenuKeys keys)
    {
        keys &= Arrows | Pages | MenuKeys.Select | MenuKeys.Cancel | MenuKeys.Special | MenuKeys.Delete | MenuKeys.Backspace;
        if ((keys & MenuKeys.Backspace) != 0)
            keys = (keys & ~MenuKeys.Backspace) | MenuKeys.Delete;   // MENU_SOUND_DELETE for both
        return keys;
    }
}
