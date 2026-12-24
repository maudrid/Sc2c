// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The save/load screen's cursor (stage 6a item 1): DoPickGame's moves
/// among the 50 slots (gameopt.c:1063-1095), and the same with the
/// autosaves above slot 0 on the Load screen (the port's addition).
/// </summary>
[Trait("Topic", "world")]
public class SaveCursorTests
{
    private static SavePick Slot(int n) => SavePick.Slot(n);

    private static SavePick Auto(int n) => SavePick.AutosaveEntry(n);

    /// <summary>gameopt.c:1063-1095 as written, for every slot and key; <paramref name="max"/> is MAX_SAVED_GAMES.</summary>
    private static int Uqm(int state, MenuKey key, int max = 50)
    {
        const int perPage = 5;
        int next = state;
        if (key is MenuKey.Left or MenuKey.PageUp)
        {
            if (next == 0)
                next = max - 1;
            else if ((next - perPage) > 0)
                next -= perPage;
            else
                next = 0;
        }
        else if (key is MenuKey.Right or MenuKey.PageDown)
        {
            if (next == max - 1)
                next = 0;
            else if ((next + perPage) < max - 1)
                next += perPage;
            else
                next = max - 1;
        }
        else if (key == MenuKey.Up)
            next = next == 0 ? max - 1 : next - 1;
        else if (key == MenuKey.Down)
            next = next == max - 1 ? 0 : next + 1;
        return next;
    }

    private static readonly MenuKey[] Moves = { MenuKey.Up, MenuKey.Down, MenuKey.Left, MenuKey.Right, MenuKey.PageUp, MenuKey.PageDown };

    [Fact]
    public void WithoutAutosavesEveryMoveIsUqms()
    {
        for (int slot = 0; slot < 50; ++slot)
            foreach (var key in Moves)
                Assert.Equal(Slot(Uqm(slot, key)), SaveCursor.Move(Slot(slot), key, 0));
    }

    [Fact]
    public void UqmsMovesAmongTheSlots()
    {
        // Spot checks of the rules' edges, apart from the copy above.
        Assert.Equal(Slot(49), SaveCursor.Move(Slot(0), MenuKey.Up, 0));
        Assert.Equal(Slot(0), SaveCursor.Move(Slot(49), MenuKey.Down, 0));
        Assert.Equal(Slot(49), SaveCursor.Move(Slot(0), MenuKey.Left, 0));
        Assert.Equal(Slot(0), SaveCursor.Move(Slot(5), MenuKey.PageUp, 0));     // 5 - 5 isn't past 0
        Assert.Equal(Slot(1), SaveCursor.Move(Slot(6), MenuKey.Left, 0));
        Assert.Equal(Slot(0), SaveCursor.Move(Slot(3), MenuKey.Left, 0));
        Assert.Equal(Slot(0), SaveCursor.Move(Slot(49), MenuKey.Right, 0));
        Assert.Equal(Slot(49), SaveCursor.Move(Slot(44), MenuKey.PageDown, 0));   // 44 + 5 isn't short of 49
        Assert.Equal(Slot(48), SaveCursor.Move(Slot(43), MenuKey.Right, 0));
        Assert.Equal(Slot(49), SaveCursor.Move(Slot(47), MenuKey.Right, 0));
        Assert.Equal(Slot(12), SaveCursor.Move(Slot(12), MenuKey.Select, 0));
        Assert.Equal(Slot(12), SaveCursor.Move(Slot(12), MenuKey.Cancel, 0));
    }

    [Fact]
    public void WithAutosavesTheListIsOneTheyAtItsTop()
    {
        Assert.Equal(new[] { Auto(0), Auto(1), Auto(2), Slot(0), Slot(1) }, Enumerable.Range(0, SaveCursor.PerPage).Select(r => SaveCursor.At(r, 3)));
        for (int row = 0; row < 53; ++row)
            Assert.Equal(row, SaveCursor.Row(SaveCursor.At(row, 3), 3));
        // Up and Down go through it whole, wrapping at its ends.
        Assert.Equal(Auto(2), SaveCursor.Move(Slot(0), MenuKey.Up, 3));
        Assert.Equal(Slot(0), SaveCursor.Move(Auto(2), MenuKey.Down, 3));
        Assert.Equal(Slot(49), SaveCursor.Move(Auto(0), MenuKey.Up, 3));
        Assert.Equal(Auto(0), SaveCursor.Move(Slot(49), MenuKey.Down, 3));
        foreach (var (back, on) in new[] { (MenuKey.Left, MenuKey.Right), (MenuKey.PageUp, MenuKey.PageDown) })
        {
            // Five rows on and back, the autosaves among them; the ends as UQM's.
            Assert.Equal(Slot(2), SaveCursor.Move(Auto(0), on, 3));
            Assert.Equal(Slot(4), SaveCursor.Move(Auto(2), on, 3));
            Assert.Equal(Auto(1), SaveCursor.Move(Slot(3), back, 3));
            Assert.Equal(Auto(0), SaveCursor.Move(Slot(2), back, 3));
            Assert.Equal(Auto(0), SaveCursor.Move(Slot(0), back, 3));
            Assert.Equal(Slot(49), SaveCursor.Move(Auto(0), back, 3));
            Assert.Equal(Slot(49), SaveCursor.Move(Slot(46), on, 3));
            Assert.Equal(Auto(0), SaveCursor.Move(Slot(49), on, 3));
        }
        Assert.Equal(Auto(1), SaveCursor.Move(Auto(1), MenuKey.Select, 3));
    }

    [Fact]
    public void WithAutosavesEveryMoveIsUqmsOverTheWholeList()
    {
        for (int autosaves = 1; autosaves <= 3; ++autosaves)
            for (int row = 0; row < 50 + autosaves; ++row)
                foreach (var key in Moves)
                    Assert.Equal(SaveCursor.At(Uqm(row, key, 50 + autosaves), autosaves),
                        SaveCursor.Move(SaveCursor.At(row, autosaves), key, autosaves));
    }

    [Fact]
    public void APlaceOffTheScreenIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveCursor.Move(Slot(50), MenuKey.Up, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveCursor.Move(Slot(-1), MenuKey.Up, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveCursor.Move(Auto(0), MenuKey.Up, 0));   // none listed
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveCursor.Move(Auto(3), MenuKey.Up, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveCursor.Move(Slot(0), MenuKey.Up, -1));
    }
}
