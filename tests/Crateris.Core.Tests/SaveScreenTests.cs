// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.World;
using Xunit;

namespace Crateris.Core.Tests;

/// <summary>
/// The save/load screen's keys (docs/plans/stage-6.md, 6a item 2; UQM's
/// PickGame): where it opens, what it refuses, the naming in place (from
/// the old name, the 63 bytes, the box's width, Escape), the messages and
/// the way back to the list. Its drawing is checked against UQM's in
/// <see cref="SaveScreenDrawingTests"/>.
/// </summary>
[Trait("Topic", "world")]
public class SaveScreenTests
{
    private static SaveSummary Save(string name = "", int year = 2155) =>
        new("game", name, null, new List<string> { "Host" }, SaveActivity.Hyperspace, null, null, null, 0, 0, null, null,
            50, 1000, 0, 1, new int[8], 0, new ModulesState(new byte[11], new byte[8], new byte[16], 0), 0,
            new List<string>(), new List<int>(), 0, year, 3, 4);

    private static SaveSummary?[] Slots(params (int Slot, SaveSummary Save)[] used)
    {
        var slots = new SaveSummary?[SaveSlots.SlotCount];
        foreach (var (slot, save) in used)
            slots[slot] = save;
        return slots;
    }

    private static readonly JoystickAlphabet Joy = new(" ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.,-!?&()",
        "ABCDEFGHIJKLMNOPQRSTUVWXYZ", "abcdefghijklmnopqrstuvwxyz");

    [Fact]
    public void ItOpensOnTheLastSlotUsed()
    {
        Assert.Equal(SavePick.Slot(17), new SaveScreen(false, SavePick.Slot(17), Slots(), null, Joy).Cursor);
        // None picked yet: the top of the list, the newest autosave where there is one (an empty slot 0 isn't what's wanted).
        Assert.Equal(SavePick.Slot(0), new SaveScreen(false, null, Slots(), null, Joy).Cursor);
        Assert.Equal(SavePick.AutosaveEntry(0), new SaveScreen(false, null, Slots(), new[] { Save(), Save() }, Joy).Cursor);
        Assert.Equal(SavePick.Slot(0), new SaveScreen(true, null, Slots(), new[] { Save() }, Joy).Cursor);
        Assert.Equal(SavePick.Slot(0), new SaveScreen(false, SavePick.Slot(0), Slots(), new[] { Save() }, Joy).Cursor);   // picked before
        // Given up, nothing was picked: the next opens at the top again.
        var none = new SaveScreen(true, null, Slots(), null, Joy);
        none.Press(SaveKey.Escape);
        Assert.Null(none.LastUsed);
        // An autosave the Save screen hasn't, or one past those there are: the top too.
        Assert.Equal(SavePick.Slot(0), new SaveScreen(true, SavePick.AutosaveEntry(0), Slots(), new[] { Save() }, Joy).Cursor);
        Assert.Equal(SavePick.AutosaveEntry(0), new SaveScreen(false, SavePick.AutosaveEntry(2), Slots(), new[] { Save() }, Joy).Cursor);
        Assert.Equal(SavePick.AutosaveEntry(0), new SaveScreen(false, SavePick.AutosaveEntry(0), Slots(), new[] { Save() }, Joy).Cursor);
        Assert.Throws<ArgumentException>(() => new SaveScreen(false, SavePick.Slot(0), new SaveSummary?[3], null, Joy));
    }

    /// <summary>The autosaves are listed newest first, so the one last loaded moves as its game, or another, is saved.</summary>
    [Fact]
    public void TheLastAutosaveUsedIsFoundByItsGame()
    {
        SaveSummary Of(string game) => Save() with { GameId = game };
        var first = new SaveScreen(false, null, Slots((4, Of("slot"))), new[] { Of("a"), Of("b") }, Joy);
        first.Press(SaveKey.Down);
        first.Press(SaveKey.Select);
        Assert.Equal((SavePick.AutosaveEntry(1), "b"), (first.LastUsed, first.LastUsedGame));
        // Its game quit, so saved: it's the newest now.
        var next = new SaveScreen(false, first.LastUsed, Slots(), new[] { Of("b"), Of("a") }, Joy, first.LastUsedGame);
        Assert.Equal((SavePick.AutosaveEntry(0), "b"), (next.Cursor, next.LastUsedGame));
        // Two others saved since: further down. Gone from the list, or on the Save screen: none, the top.
        var later = new SaveScreen(false, first.LastUsed, Slots(), new[] { Of("c"), Of("a"), Of("b") }, Joy, "b");
        Assert.Equal(SavePick.AutosaveEntry(2), later.Cursor);
        var gone = new SaveScreen(false, first.LastUsed, Slots(), new[] { Of("c"), Of("a") }, Joy, "b");
        Assert.Equal((SavePick.AutosaveEntry(0), null, null), (gone.Cursor, gone.LastUsed, gone.LastUsedGame));
        var save = new SaveScreen(true, first.LastUsed, Slots(), new[] { Of("b") }, Joy, "b");
        Assert.Equal((SavePick.Slot(0), null, null), (save.Cursor, save.LastUsed, save.LastUsedGame));
        // The list read afresh, a third game's autosave made meanwhile: the cursor goes with its game's.
        var reread = new SaveScreen(false, null, Slots(), new[] { Of("a"), Of("b") }, Joy);
        reread.Press(SaveKey.Down);
        reread.Press(SaveKey.Select);
        reread.Loaded(false);
        reread.Reload(Slots(), new[] { Of("c"), Of("a"), Of("b") });
        Assert.Equal(SavePick.AutosaveEntry(2), reread.Cursor);
        reread.Reload(Slots(), new[] { Of("d"), Of("c"), Of("a") });   // gone: where it was
        Assert.Equal(SavePick.AutosaveEntry(2), reread.Cursor);
        reread.Reload(Slots(), new[] { Of("d"), Of("c") });   // the list shorter: on the last
        Assert.Equal(SavePick.AutosaveEntry(1), reread.Cursor);
        // A slot has no game to find it by.
        first.Loaded(false);
        for (int i = 0; i < 5; ++i)
            first.Press(SaveKey.Down);
        first.Press(SaveKey.Select);
        Assert.Equal((SavePick.Slot(4), null), (first.LastUsed, first.LastUsedGame));
    }

    [Fact]
    public void TheCursorMovesAsDoPickGamesAndTheSelectRefusesAnEmptySlotToLoad()
    {
        var s = new SaveScreen(false, SavePick.Slot(0), Slots((3, Save("three"))), null, Joy);
        Assert.Equal(SaveScreenResult.Moved, s.Press(SaveKey.Up));
        Assert.Equal(SavePick.Slot(49), s.Cursor);
        Assert.Equal(SaveScreenResult.Moved, s.Press(SaveKey.PageDown));
        Assert.Equal(SavePick.Slot(0), s.Cursor);
        Assert.Equal(SaveScreenResult.Moved, s.Press(SaveKey.Right));
        Assert.Equal(SavePick.Slot(5), s.Cursor);
        Assert.Equal(SaveScreenResult.Moved, s.Press(SaveKey.Left));
        Assert.Equal(SavePick.Slot(0), s.Cursor);
        // Keys the list doesn't take.
        Assert.Equal(SaveScreenResult.None, s.Press(SaveKey.Home));
        Assert.Equal(SaveScreenResult.None, s.Press(SaveKey.Backspace));
        Assert.Equal(SaveScreenResult.None, s.Press(null, "a"));
        // An empty slot to load: refused, nothing else.
        Assert.Equal(SaveScreenResult.Refused, s.Press(SaveKey.Select));
        Assert.Equal(SaveScreenState.List, s.State);
        Assert.Equal(SavePick.Slot(0), s.LastUsed);
        s.Press(SaveKey.Down);
        s.Press(SaveKey.Down);
        s.Press(SaveKey.Down);
        Assert.Equal(SaveScreenResult.Load, s.Press(SaveKey.Select));
        Assert.Equal(SaveScreenState.Loading, s.State);
        Assert.Equal(SavePick.Slot(3), s.LastUsed);
        Assert.Equal(SavePick.Slot(3), s.Pending.Pick);
        // A load that fails: the list again.
        Assert.Equal(SaveScreenResult.BackToList, s.Loaded(false));
        Assert.Equal(SaveScreenState.List, s.State);
        Assert.Equal(SaveScreenResult.Load, s.Press(SaveKey.Select));
        Assert.Equal(SaveScreenResult.Closed, s.Loaded(true));
        Assert.True(s.Success);
        Assert.Throws<InvalidOperationException>(() => s.Loaded(true));
    }

    [Theory]
    [InlineData(SaveKey.Cancel)]
    [InlineData(SaveKey.Escape)]
    public void CancelAndEscapeLeaveTheList(SaveKey key)
    {
        var s = new SaveScreen(true, SavePick.Slot(4), Slots(), null, Joy);
        s.Press(SaveKey.Down);
        Assert.Equal(SaveScreenResult.Closed, s.Press(key));
        Assert.Equal(SaveScreenState.Closed, s.State);
        Assert.False(s.Success);
        Assert.Equal(SavePick.Slot(4), s.LastUsed);   // not picked: the last slot used as it was
        Assert.Equal(SaveScreenResult.None, s.Press(SaveKey.Select));
    }

    [Fact]
    public void TheAutosavesAreTheLoadScreensAlone()
    {
        var auto = new[] { Save("newest"), Save("older") };
        var load = new SaveScreen(false, SavePick.Slot(0), Slots(), auto, Joy);
        Assert.Equal(SaveScreenResult.Moved, load.Press(SaveKey.Up));
        Assert.Equal(SavePick.AutosaveEntry(1), load.Cursor);
        Assert.Equal("older", load.Selected!.Name);
        Assert.Equal(SaveScreenResult.Load, load.Press(SaveKey.Select));
        Assert.Equal(SavePick.AutosaveEntry(1), load.LastUsed);
        var save = new SaveScreen(true, SavePick.Slot(0), Slots(), auto, Joy);
        Assert.Empty(save.Autosaves);
        save.Press(SaveKey.Up);
        Assert.Equal(SavePick.Slot(49), save.Cursor);
        // Read afresh with fewer autosaves: the cursor kept among them, or on slot 0.
        load.Loaded(false);
        load.Reload(Slots(), new[] { Save("only") });
        Assert.Equal(SavePick.AutosaveEntry(0), load.Cursor);
        load.Reload(Slots(), null);
        Assert.Equal(SavePick.Slot(0), load.Cursor);
    }

    [Fact]
    public void ASlotIsNamedFromItsOldName()
    {
        var s = new SaveScreen(true, SavePick.Slot(2), Slots((2, Save("Old"))), null, Joy);
        Assert.Equal(SaveScreenResult.Naming, s.Press(SaveKey.Select));
        Assert.Equal(SaveScreenState.Naming, s.State);
        Assert.Equal("Old", s.Name!.Text);
        Assert.Equal(3, s.Name.Cursor);
        Assert.Equal(SaveScreenResult.NameChanged, s.Press(null, " one"));
        // The menu's cancel alone does nothing while naming; Space types.
        Assert.Equal(SaveScreenResult.None, s.Press(SaveKey.Cancel));
        Assert.Equal(SaveScreenResult.Save, s.Press(SaveKey.Select));
        Assert.Equal(SaveScreenState.Saving, s.State);
        Assert.Equal((SavePick.Slot(2), "Old one"), s.Pending);
        Assert.Equal(SaveScreenResult.Closed, s.Saved(true));
        Assert.True(s.Success);
        Assert.Equal(SavePick.Slot(2), s.LastUsed);
    }

    [Fact]
    public void EscapeGivesUpTheNamingBackToTheList()
    {
        var s = new SaveScreen(true, SavePick.Slot(0), Slots((0, Save("Kept"))), null, Joy);
        s.Press(SaveKey.Select);
        s.Press(null, "xyz");
        Assert.Equal(SaveScreenResult.BackToList, s.Press(SaveKey.Escape));
        Assert.Equal(SaveScreenState.List, s.State);
        Assert.Equal(SavePick.Slot(0), s.LastUsed);   // picked, so the last slot used
        Assert.Throws<InvalidOperationException>(() => s.Saved(true));
        // Named again: from the old name, not what was typed.
        s.Press(SaveKey.Select);
        Assert.Equal("Kept", s.Name!.Text);
    }

    [Fact]
    public void ANameKeepsUnderSixtyFourBytes()
    {
        var s = new SaveScreen(true, SavePick.Slot(0), Slots(), null, Joy);
        s.Press(SaveKey.Select);
        Assert.Equal("", s.Name!.Text);
        foreach (char c in new string('x', 70))
            s.Press(null, c.ToString());
        Assert.Equal(SaveSummary.MaxNameBytes, s.Name.ByteCount);
        Assert.Equal(SaveScreenResult.Refused, s.Press(null, "y"));
        // Two-byte characters: 31 of them (62 bytes), then one byte more.
        var t = new SaveScreen(true, SavePick.Slot(0), Slots(), null, Joy);
        t.Press(SaveKey.Select);
        for (int i = 0; i < 40; ++i)
            t.Press(null, "é");
        Assert.Equal(31, t.Name!.Length);
        Assert.Equal(SaveScreenResult.NameChanged, t.Press(null, "x"));
        Assert.Equal(SaveScreenResult.Refused, t.Press(null, "x"));
        Assert.Equal(63, t.Name.ByteCount);
    }

    [Fact]
    public void ANameWiderThanItsBoxIsRefusedAndUndone()
    {
        var s = new SaveScreen(true, SavePick.Slot(0), Slots(), null, Joy) { NameChanged = e => e.Length <= 5 };
        s.Press(SaveKey.Select);
        Assert.Equal(SaveScreenResult.NameChanged, s.Press(null, "abcde"));
        Assert.Equal(SaveScreenResult.Refused, s.Press(null, "f"));
        Assert.Equal("abcde", s.Name!.Text);
        Assert.Equal(5, s.Name.Cursor);
        Assert.Equal(SaveScreenResult.NameChanged, s.Press(SaveKey.Left));
        Assert.Equal(SaveScreenResult.Refused, s.Press(null, "g"));
        Assert.Equal(("abcde", 4), (s.Name.Text, s.Name.Cursor));
    }

    [Fact]
    public void AFailedSaveSaysSoUntilAKeyThenTheList()
    {
        var s = new SaveScreen(true, SavePick.Slot(1), Slots(), null, Joy);
        s.Press(SaveKey.Select);
        s.Press(SaveKey.Select);
        Assert.Equal(SaveScreenResult.Problem, s.Saved(false));
        Assert.Equal(SaveScreenState.Problem, s.State);
        Assert.False(s.Success);
        Assert.Equal(SaveScreenResult.None, s.Press(null));
        Assert.Equal(SaveScreenResult.BackToList, s.Press(null, "q"));
        Assert.Equal(SaveScreenState.List, s.State);
        Assert.Equal(SavePick.Slot(1), s.Cursor);
        Assert.Equal(SavePick.Slot(1), s.LastUsed);
        s.Reload(Slots((1, Save("now"))), null);
        Assert.Equal("now", s.Selected!.Name);
    }
}

/// <summary>getchar.c's DoTextEntry (<see cref="TextEntry"/>): the editing keys and the joystick alphabet.</summary>
[Trait("Topic", "world")]
public class TextEntryTests
{
    private static readonly JoystickAlphabet Joy = new(" ABC", "ABC", "abc");

    [Fact]
    public void TheEditingKeysEditAndMove()
    {
        var e = new TextEntry("abc", 64, null);
        Assert.Equal(3, e.Cursor);
        Assert.Equal(TextEntryStep.None, e.Step(null, TextKey.Delete));   // nothing after the cursor
        Assert.Equal(TextEntryStep.None, e.Step(null, TextKey.End));
        Assert.Equal(TextEntryStep.None, e.Step(null, TextKey.Right));
        Assert.Equal(TextEntryStep.Changed, e.Step(null, TextKey.Home));
        Assert.Equal(TextEntryStep.None, e.Step(null, TextKey.Backspace));
        Assert.Equal(TextEntryStep.None, e.Step(null, TextKey.Left));
        Assert.Equal(TextEntryStep.Changed, e.Step(null, TextKey.Delete));
        Assert.Equal(("bc", 0), (e.Text, e.Cursor));
        e.Step(null, TextKey.Right);
        Assert.Equal(TextEntryStep.Changed, e.Step("X", null));
        Assert.Equal(("bXc", 2), (e.Text, e.Cursor));
        e.Step(null, TextKey.Backspace);
        e.Step(null, TextKey.Backspace);
        Assert.Equal(("c", 0), (e.Text, e.Cursor));
        e.Step(null, TextKey.End);
        Assert.Equal(1, e.Cursor);
        Assert.Equal(TextEntryStep.Done, e.Step(null, TextKey.Select));
        Assert.Equal(TextEntryStep.Cancelled, e.Step(null, TextKey.Cancel));
    }

    [Fact]
    public void OnlyPrintableCharactersGoIn()
    {
        var e = new TextEntry("", 64, null);
        e.Step("\u0007\u007f\u0090a é\U0001F600", null);
        Assert.Equal("a é\U0001F600", e.Text);
        Assert.True(TextEntry.IsPrint(new System.Text.Rune(0xF900)));
        Assert.False(TextEntry.IsPrint(new System.Text.Rune(0xF8FF)));
        Assert.False(TextEntry.IsPrint(new System.Text.Rune(0xA0)));
    }

    [Fact]
    public void TheJoystickAlphabetStepsTheCharacterAtTheCursor()
    {
        var e = new TextEntry("", 64, Joy);
        // At the end: a new character, the alphabet's first one stepped (space, then A), the cursor where it was.
        Assert.Equal(TextEntryStep.Changed, e.Step(null, TextKey.Down));
        Assert.Equal(("A", 0), (e.Text, e.Cursor));
        Assert.True(e.JoystickMode);
        e.Step(null, TextKey.Down);
        Assert.Equal("B", e.Text);
        e.Step(null, TextKey.Up);
        e.Step(null, TextKey.Up);
        Assert.Equal(" ", e.Text);
        e.Step(null, TextKey.Up);
        Assert.Equal("C", e.Text);   // wrapped
        // PageUp on a character switches its case; at the end, the register new ones take.
        e.Step(null, TextKey.PageUp);
        Assert.Equal("c", e.Text);
        e.Step(null, TextKey.Down);
        Assert.Equal(" ", e.Text);   // 'c' steps on past the alphabet's end to its first, the space
        e.Step(null, TextKey.End);
        e.Step(null, TextKey.PageDown);
        Assert.False(e.UpperRegister);
        e.Step(null, TextKey.Down);
        Assert.Equal((" a", 1), (e.Text, e.Cursor));   // lower case, put at the cursor
        e.Step("x", null);
        Assert.False(e.JoystickMode);
    }

    [Fact]
    public void ARefusedChangeIsUndoneWholly()
    {
        var e = new TextEntry("ab", 64, null) { Changed = t => !t.Text.Contains('!') };
        Assert.Equal(TextEntryStep.Refused, e.Step("c!d", null));
        Assert.Equal(("ab", 2), (e.Text, e.Cursor));
        Assert.Throws<ArgumentException>(() => new TextEntry(new string('x', 64), 64, null));
    }
}

/// <summary>The save/load screen's testing entry: --save-screen and --save-screen-keys.</summary>
[Trait("Topic", "world")]
public class SaveScreenScriptTests
{
    [Fact]
    public void TheModeTheFrameAndTheKeysParse()
    {
        var s = SaveScreenScript.Parse("save", "down,select,type:Ab c,backspace,escape");
        Assert.True(s.Saving);
        Assert.Equal(SaveScreenScript.DefaultFrame, s.Frame);
        Assert.Equal(new (SaveKey?, string?)[]
        {
            (SaveKey.Down, null), (SaveKey.Select, null), (null, "A"), (null, "b"), (null, " "), (null, "c"),
            (SaveKey.Backspace, null), (SaveKey.Escape, null),
        }, s.Steps);
        var l = SaveScreenScript.Parse("load:100", null);
        Assert.False(l.Saving);
        Assert.Equal(100, l.Frame);
        Assert.Empty(l.Steps);
        foreach (var (mode, keys) in new[] { ("quit", ""), ("save:0", ""), ("save:x", ""), ("save:1:2", ""), ("save", "jump"), ("save", "type:") })
            Assert.Throws<ArgumentException>(() => SaveScreenScript.Parse(mode, keys));
    }

    [Fact]
    public void TheKeysAloneAreForTheScreensTheGameMenuOpens()
    {
        // Stage 6a item 3: --save-screen-keys without --save-screen gives its keys to the screens a --script's game
        // menu opens; nothing opens on its own.
        var k = SaveScreenScript.Parse(null, "select,type:A,select");
        Assert.Null(k.Saving);
        Assert.Equal(new (SaveKey?, string?)[] { (SaveKey.Select, null), (null, "A"), (SaveKey.Select, null) }, k.Steps);
        Assert.Throws<ArgumentException>(() => SaveScreenScript.Parse(null, "jump"));
    }
}
