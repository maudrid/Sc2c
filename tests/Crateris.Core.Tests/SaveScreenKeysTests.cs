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

/// <summary>The save/load screen's keyboard (stage 6a item 2, reading (cp)).</summary>
[Trait("Topic", "world")]
public class SaveScreenKeysTests
{
    private const SaveScreenState List = SaveScreenState.List, Naming = SaveScreenState.Naming;

    [Theory]
    [InlineData(SaveInputKey.Enter, SaveKey.Select)]
    [InlineData(SaveInputKey.Space, SaveKey.Select)]
    [InlineData(SaveInputKey.Escape, SaveKey.Escape)]
    [InlineData(SaveInputKey.Backspace, SaveKey.Cancel)]
    [InlineData(SaveInputKey.Up, SaveKey.Up)]
    [InlineData(SaveInputKey.PageDown, SaveKey.PageDown)]
    public void TheListTakesTheMenusKeys(SaveInputKey input, SaveKey key) =>
        Assert.Equal((key, (string?)null), new SaveScreenKeys().Down(input, input == SaveInputKey.Space ? ' ' : 0, false, List));

    [Fact]
    public void TheListTypesNothing() =>
        Assert.Null(new SaveScreenKeys().Down(SaveInputKey.Other, 'a', false, List));

    [Fact]
    public void TheNamingTypesCharactersSpaceToo()
    {
        var keys = new SaveScreenKeys();
        Assert.Equal(((SaveKey?)null, "a"), keys.Down(SaveInputKey.Other, 'a', false, Naming));
        Assert.Equal(((SaveKey?)null, " "), keys.Down(SaveInputKey.Space, ' ', false, Naming));
        Assert.Equal(((SaveKey?)null, "é"), keys.Down(SaveInputKey.Other, 'é', false, Naming));
        Assert.Null(keys.Down(SaveInputKey.Other, 0x07, false, Naming));   // a control character types nothing
        Assert.Equal((SaveKey.Backspace, (string?)null), keys.Down(SaveInputKey.Backspace, 0, false, Naming));
        Assert.Equal((SaveKey.Select, (string?)null), keys.Down(SaveInputKey.Enter, 0, false, Naming));
    }

    [Fact]
    public void TheProblemsMessageTakesAnyCharacter() =>
        Assert.Equal(((SaveKey?)null, "x"), new SaveScreenKeys().Down(SaveInputKey.Other, 'x', false, SaveScreenState.Problem));

    [Fact]
    public void RepeatsMoveAndTypeButSelectAndLeaveActOnce()
    {
        var keys = new SaveScreenKeys();
        Assert.Equal((SaveKey.Down, (string?)null), keys.Down(SaveInputKey.Down, 0, true, List));
        Assert.Equal(((SaveKey?)null, "a"), keys.Down(SaveInputKey.Other, 'a', true, Naming));
        Assert.Null(keys.Down(SaveInputKey.Enter, 0, true, List));
        Assert.Null(keys.Down(SaveInputKey.Escape, 0, true, Naming));
        Assert.Null(keys.Down(SaveInputKey.Backspace, 0, true, List));
        Assert.Equal((SaveKey.Backspace, (string?)null), keys.Down(SaveInputKey.Backspace, 0, true, Naming));
    }

    [Fact]
    public void SpaceHeldFromTheListTypesNoSpacesUntilItComesUp()
    {
        var keys = new SaveScreenKeys();
        Assert.Equal((SaveKey.Select, (string?)null), keys.Down(SaveInputKey.Space, ' ', false, List));
        // The slot picked, the naming opens; Space still held repeats and types nothing.
        Assert.Null(keys.Down(SaveInputKey.Space, ' ', true, Naming));
        Assert.Null(keys.Down(SaveInputKey.Space, ' ', true, Naming));
        keys.Up(SaveInputKey.Space);
        Assert.Equal(((SaveKey?)null, " "), keys.Down(SaveInputKey.Space, ' ', false, Naming));
        Assert.Equal(((SaveKey?)null, " "), keys.Down(SaveInputKey.Space, ' ', true, Naming));
    }

    [Fact]
    public void ASelectKeyPressedAfreshWasLetGoThoughItsComingUpWasMissed()
    {
        var keys = new SaveScreenKeys();
        keys.Down(SaveInputKey.Space, ' ', false, List);
        // Its coming up missed (the window left with it held): a fresh press types, and its repeats too.
        Assert.Equal(((SaveKey?)null, " "), keys.Down(SaveInputKey.Space, ' ', false, Naming));
        Assert.Equal(((SaveKey?)null, " "), keys.Down(SaveInputKey.Space, ' ', true, Naming));
    }

    [Fact]
    public void AnotherKeyComingUpDoesntLetTheSelectKeyGo()
    {
        var keys = new SaveScreenKeys();
        keys.Down(SaveInputKey.Space, ' ', false, List);
        keys.Up(SaveInputKey.Enter);
        Assert.Null(keys.Down(SaveInputKey.Space, ' ', true, Naming));
    }
}
