// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.World;

/// <summary>The keyboard's keys the save/load screen tells apart; every other key is <see cref="Other"/>.</summary>
public enum SaveInputKey { Up, Down, Left, Right, PageUp, PageDown, Enter, Escape, Home, End, Delete, Backspace, Space, Other }

/// <summary>
/// The save/load screen's keyboard (stage 6a item 2, reading (cp)): a key
/// going down as the screen's key and the character it types. The list's
/// keys are the game's menus' (Enter and Space select, Esc and Backspace
/// leave, not UQM's Space as cancel); the naming's a line's (characters
/// typed, Space too; Backspace, Delete, Home, End, the arrows; Enter keeps
/// the name, Esc gives it up; Up, Down, PageUp and PageDown the joystick
/// alphabet's). A held key's repeats move and type, as UQM's menus repeat;
/// Select, Escape and Cancel act once. The key that selected stays held
/// until it comes up: its repeats do nothing, so Space held on the list
/// doesn't type spaces into the name it opened.
/// </summary>
public sealed class SaveScreenKeys
{
    private SaveInputKey? _selectHeld;

    /// <summary>
    /// A key going down (<paramref name="echo"/>: a held key's repeat) in
    /// the screen's <paramref name="state"/>, the character it gives in
    /// <paramref name="unicode"/> (0 for none): the screen's key and the
    /// text typed, or null for nothing. The save problem's message takes any
    /// character as a key.
    /// </summary>
    public (SaveKey? Key, string? Typed)? Down(SaveInputKey input, int unicode, bool echo, SaveScreenState? state)
    {
        if (echo && _selectHeld == input)
            return null;
        if (_selectHeld == input)
            _selectHeld = null;   // pressed afresh: it was let go, its coming up missed (the window left meanwhile)
        bool naming = state == SaveScreenState.Naming;
        SaveKey? key = input switch
        {
            SaveInputKey.Up => SaveKey.Up,
            SaveInputKey.Down => SaveKey.Down,
            SaveInputKey.Left => SaveKey.Left,
            SaveInputKey.Right => SaveKey.Right,
            SaveInputKey.PageUp => SaveKey.PageUp,
            SaveInputKey.PageDown => SaveKey.PageDown,
            SaveInputKey.Enter => SaveKey.Select,
            SaveInputKey.Escape => SaveKey.Escape,
            SaveInputKey.Home => SaveKey.Home,
            SaveInputKey.End => SaveKey.End,
            SaveInputKey.Delete => SaveKey.Delete,
            SaveInputKey.Backspace => naming ? SaveKey.Backspace : SaveKey.Cancel,
            SaveInputKey.Space when !naming => SaveKey.Select,
            _ => null,
        };
        string? typed = (naming || state == SaveScreenState.Problem) && key is null && unicode >= 0x20
            && System.Text.Rune.IsValid(unicode) ? char.ConvertFromUtf32(unicode) : null;
        if (key is null && typed is null)
            return null;
        if (echo && key is SaveKey.Select or SaveKey.Escape or SaveKey.Cancel)
            return null;
        if (key == SaveKey.Select)
            _selectHeld = input;
        return (key, typed);
    }

    /// <summary>A key coming up: the select key no longer held.</summary>
    public void Up(SaveInputKey input)
    {
        if (_selectHeld == input)
            _selectHeld = null;
    }
}
