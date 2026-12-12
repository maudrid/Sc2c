// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/gameopt.c DoPickGame's moves,
// SAVES_PER_PAGE, MAX_SAVED_GAMES),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and
// the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Systems;

namespace Crateris.Core.World;

/// <summary>
/// Where the save/load screen's cursor is: a slot (0 to 49), or on the Load
/// screen an entry of the autosaves' page (0 its first, the newest).
/// </summary>
public readonly record struct SavePick(bool Autosave, int Index)
{
    /// <summary>A slot.</summary>
    public static SavePick Slot(int slot) => new(false, slot);

    /// <summary>An entry of the autosaves' page.</summary>
    public static SavePick AutosaveEntry(int entry) => new(true, entry);
}

/// <summary>
/// The save/load screen's cursor (stage 6a item 1, for item 2's screen):
/// DoPickGame's moves among UQM's 50 slots (gameopt.c:1063-1095), and the
/// port's autosaves' page before slot 0 on the Load screen (the stage 6
/// plan's 6a item 1; differences.md). Pure: the screen keeps the cursor.
/// </summary>
public static class SaveCursor
{
    /// <summary>MAX_SAVED_GAMES.</summary>
    public const int Slots = SaveSlots.SlotCount;

    /// <summary>SAVES_PER_PAGE (gameopt.c): the slots a page shows.</summary>
    public const int PerPage = 5;

    private const int Last = Slots - 1;

    /// <summary>
    /// Where <paramref name="key"/> takes the cursor from <paramref name="at"/>.
    /// <paramref name="autosaves"/> is the autosaves' page's entries: 0 for
    /// none, and always 0 on the Save screen, which has no page.
    ///
    /// Among the slots, UQM's moves: Up and Down a slot, wrapping between 0
    /// and 49; Left and PageUp five back (49 from slot 0, slot 0 from 1 to
    /// 5), Right and PageDown five on (slot 0 from 49, slot 49 from 44 to
    /// 48). With autosaves, Up, Left and PageUp at slot 0 go to the page's
    /// last entry instead of slot 49. On the page, Up and Down move between
    /// its entries; Up at its first entry, and Left or PageUp anywhere on
    /// it, go to slot 49; Down at its last entry, and Right or PageDown
    /// anywhere on it, go to slot 0. Other keys leave it where it is.
    /// </summary>
    public static SavePick Move(SavePick at, MenuKey key, int autosaves)
    {
        if (autosaves < 0)
            throw new ArgumentOutOfRangeException(nameof(autosaves), $"{autosaves} autosaves");
        if (at.Autosave ? at.Index < 0 || at.Index >= autosaves : at.Index is < 0 or > Last)
            throw new ArgumentOutOfRangeException(nameof(at), $"{at} isn't on the screen ({autosaves} autosaves)");
        if (at.Autosave)
        {
            return key switch
            {
                MenuKey.Up => at.Index == 0 ? SavePick.Slot(Last) : SavePick.AutosaveEntry(at.Index - 1),
                MenuKey.Down => at.Index == autosaves - 1 ? SavePick.Slot(0) : SavePick.AutosaveEntry(at.Index + 1),
                MenuKey.Left or MenuKey.PageUp => SavePick.Slot(Last),
                MenuKey.Right or MenuKey.PageDown => SavePick.Slot(0),
                _ => at,
            };
        }
        int slot = at.Index;
        switch (key)
        {
            case MenuKey.Left or MenuKey.PageUp:
                if (slot == 0)
                    return autosaves > 0 ? SavePick.AutosaveEntry(autosaves - 1) : SavePick.Slot(Last);
                return SavePick.Slot(slot - PerPage > 0 ? slot - PerPage : 0);
            case MenuKey.Right or MenuKey.PageDown:
                if (slot == Last)
                    return SavePick.Slot(0);
                return SavePick.Slot(slot + PerPage < Last ? slot + PerPage : Last);
            case MenuKey.Up:
                if (slot == 0)
                    return autosaves > 0 ? SavePick.AutosaveEntry(autosaves - 1) : SavePick.Slot(Last);
                return SavePick.Slot(slot - 1);
            case MenuKey.Down:
                return SavePick.Slot(slot == Last ? 0 : slot + 1);
            default:
                return at;
        }
    }
}
