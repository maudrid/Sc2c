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
/// among the 50 slots (gameopt.c:1063-1095), and the autosaves' page before
/// slot 0 on the Load screen (the port's addition).
/// </summary>
[Trait("Topic", "world")]
public class SaveCursorTests
{
    private static SavePick Slot(int n) => SavePick.Slot(n);

    private static SavePick Auto(int n) => SavePick.AutosaveEntry(n);

    /// <summary>gameopt.c:1063-1095 as written, for every slot and key.</summary>
    private static int Uqm(int state, MenuKey key)
    {
        const int max = 50, perPage = 5;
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
    public void WithAutosavesUpLeftAndPageUpAtSlotZeroEnterThePageOnItsLastEntry()
    {
        foreach (var key in new[] { MenuKey.Up, MenuKey.Left, MenuKey.PageUp })
        {
            Assert.Equal(Auto(2), SaveCursor.Move(Slot(0), key, 3));
            Assert.Equal(Auto(0), SaveCursor.Move(Slot(0), key, 1));
        }
        // Every other move among the slots is UQM's, the page there or not.
        for (int slot = 0; slot < 50; ++slot)
            foreach (var key in Moves)
                if (slot != 0 || key is MenuKey.Down or MenuKey.Right or MenuKey.PageDown)
                    Assert.Equal(Slot(Uqm(slot, key)), SaveCursor.Move(Slot(slot), key, 3));
    }

    [Fact]
    public void OnThePageUpAndDownMoveAndItsEndsAndSideKeysLeaveIt()
    {
        Assert.Equal(Auto(0), SaveCursor.Move(Auto(1), MenuKey.Up, 3));
        Assert.Equal(Auto(2), SaveCursor.Move(Auto(1), MenuKey.Down, 3));
        Assert.Equal(Slot(49), SaveCursor.Move(Auto(0), MenuKey.Up, 3));      // Up at its first entry
        Assert.Equal(Slot(0), SaveCursor.Move(Auto(2), MenuKey.Down, 3));     // Down from its last
        for (int entry = 0; entry < 3; ++entry)
        {
            Assert.Equal(Slot(49), SaveCursor.Move(Auto(entry), MenuKey.Left, 3));
            Assert.Equal(Slot(49), SaveCursor.Move(Auto(entry), MenuKey.PageUp, 3));
            Assert.Equal(Slot(0), SaveCursor.Move(Auto(entry), MenuKey.Right, 3));
            Assert.Equal(Slot(0), SaveCursor.Move(Auto(entry), MenuKey.PageDown, 3));
            Assert.Equal(Auto(entry), SaveCursor.Move(Auto(entry), MenuKey.Select, 3));
        }
        // A page of one: Up goes to slot 49, Down to slot 0.
        Assert.Equal(Slot(49), SaveCursor.Move(Auto(0), MenuKey.Up, 1));
        Assert.Equal(Slot(0), SaveCursor.Move(Auto(0), MenuKey.Down, 1));
    }

    [Fact]
    public void APlaceOffTheScreenIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveCursor.Move(Slot(50), MenuKey.Up, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveCursor.Move(Slot(-1), MenuKey.Up, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveCursor.Move(Auto(0), MenuKey.Up, 0));   // no page
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveCursor.Move(Auto(3), MenuKey.Up, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveCursor.Move(Slot(0), MenuKey.Up, -1));
    }
}
