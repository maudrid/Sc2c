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
/// screen one of the autosaves its list begins with (0 the first, the newest).
/// </summary>
public readonly record struct SavePick(bool Autosave, int Index)
{
    /// <summary>A slot.</summary>
    public static SavePick Slot(int slot) => new(false, slot);

    /// <summary>One of the autosaves, the newest 0.</summary>
    public static SavePick AutosaveEntry(int entry) => new(true, entry);
}

/// <summary>
/// The save/load screen's cursor (stage 6a item 1, for item 2's screen):
/// DoPickGame's moves among UQM's 50 slots (gameopt.c:1063-1095), with the
/// port's autosaves above slot 0 in the Load screen's list, so its first
/// page shows them (differences.md). Pure: the screen keeps the cursor.
/// </summary>
public static class SaveCursor
{
    /// <summary>MAX_SAVED_GAMES.</summary>
    public const int Slots = SaveSlots.SlotCount;

    /// <summary>SAVES_PER_PAGE (gameopt.c): the rows a page shows.</summary>
    public const int PerPage = 5;

    /// <summary>The row <paramref name="pick"/> is in the list, from 0: the autosaves' first, then the slots'.</summary>
    public static int Row(SavePick pick, int autosaves) => pick.Autosave ? pick.Index : autosaves + pick.Index;

    /// <summary>What's in the list's row <paramref name="row"/>.</summary>
    public static SavePick At(int row, int autosaves) =>
        row < autosaves ? SavePick.AutosaveEntry(row) : SavePick.Slot(row - autosaves);

    /// <summary>
    /// Where <paramref name="key"/> takes the cursor from <paramref name="at"/>.
    /// <paramref name="autosaves"/> is how many autosaves the list begins
    /// with: always 0 on the Save screen, which has none.
    ///
    /// UQM's moves, over the whole list: Up and Down a row, wrapping between
    /// its first and its last (slot 49); Left and PageUp five back (the last
    /// from the first, the first from the five after it), Right and PageDown
    /// five on (the first from the last, the last from the five before it).
    /// Other keys leave it where it is.
    /// </summary>
    public static SavePick Move(SavePick at, MenuKey key, int autosaves)
    {
        if (autosaves < 0)
            throw new ArgumentOutOfRangeException(nameof(autosaves), $"{autosaves} autosaves");
        if (at.Index < 0 || at.Index >= (at.Autosave ? autosaves : Slots))
            throw new ArgumentOutOfRangeException(nameof(at), $"{at} isn't on the screen ({autosaves} autosaves)");
        int row = Row(at, autosaves), last = autosaves + Slots - 1;
        return At(key switch
        {
            MenuKey.Left or MenuKey.PageUp => row == 0 ? last : Math.Max(row - PerPage, 0),
            MenuKey.Right or MenuKey.PageDown => row == last ? 0 : Math.Min(row + PerPage, last),
            MenuKey.Up => row == 0 ? last : row - 1,
            MenuKey.Down => row == last ? 0 : row + 1,
            _ => row,
        }, autosaves);
    }
}
