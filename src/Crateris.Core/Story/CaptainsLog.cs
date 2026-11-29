// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.Story;

/// <summary>
/// The hypnotised captain's log (the owner's decision of 2026-11-29, stage
/// 3c item 10): what the hypnotised player's screen shows while their ship
/// is on its 15 days' journey to the Ur-Quan, an entry every 3 game days,
/// each added below the ones before, so they see time pass and don't think
/// the game has stopped. The owner's words, kept here alone so they can be
/// reworded: the date is scrambled (▒, which a screen whose font can't draw
/// it shows as the closest it can), the last entry the Ur-Quan's call,
/// shown faint. Not UQM's: UQM's player sees a black screen for the days.
/// </summary>
public static class CaptainsLog
{
    /// <summary>One entry: the journey's day it's added on (from the fade's end), its text, and whether it's shown faint.</summary>
    public sealed record Entry(int Day, string Text, bool Faint = false);

    /// <summary>The scrambled date's character (U+2592 MEDIUM SHADE).</summary>
    public const char Scrambled = '▒';

    /// <summary>The entries, in order.</summary>
    public static readonly IReadOnlyList<Entry> Entries = new Entry[]
    {
        new(0, "Captain's log, ▒▒▒ ▒▒.▒▒▒▒: There is no more time to wait. We end this war today!"),
        new(3, "Captain's log, ▒▒▒ ▒▒.▒▒▒▒: We plotted a new course to... um..."),
        new(6, "Captain's log, ▒▒▒ ▒▒.▒▒▒▒: The crew keep asking where we're going. I told them. I'm sure I told them."),
        new(9, "Captain's log, ▒▒▒ ▒▒.▒▒▒▒: There is something I must... do... Ah, yes. Kill the Ur-Quan!"),
        new(12, "...answer our transmissions...", Faint: true),
    };
}
