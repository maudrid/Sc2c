// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/planets/generate/genpet.c's
// ZapToUrquanEncounter: FadeScreen (FadeAllToBlack, ONE_SECOND * 2), then
// MoveGameClockDays (LOST_DAYS)), Copyright Paul Reiche, Fred Ford and
// Toys for Bob, Inc. 1992-2002, and the UQM contributors, under the GNU GPL
// 2 or later.

using Crateris.Core.Story;
using Crateris.Core.Systems;

namespace Crateris.Core.World;

/// <summary>
/// The hypnotised ship's own journey to the Ur-Quan (the owner's decision
/// of 2026-11-29, replacing stage 3c item 10's everyone's story pause): as
/// the Talking Pet's talk ends, its player's screen fades to black over
/// UQM's two seconds (<see cref="FadeLeft"/>, world frames; the ship still
/// where it was, stopped), then the ship is gone from everyone else's
/// screens for <see cref="Days"/> game days on the shared clock, which runs on for
/// everyone, while its player reads the captain's log
/// (<see cref="CaptainsLog"/>); then it's put at the Ur-Quan and charged
/// the fuel for the way (<see cref="GameWorld"/>'s journey's end). Counted
/// from the fade's end (<see cref="Start"/>: the date and the frames into
/// that day), so the host's pause stops it as it stops the clock and a
/// story pause's skipped days count toward it. Saved with the ship (save
/// version 18), always with its fade done.
/// </summary>
public sealed class HypnosisJourney
{
    /// <summary>
    /// The journey's length in game days: 5, not UQM's LOST_DAYS 15
    /// (<see cref="PetsWorld.LostDays"/>; the owner's decision of 2026-11-29,
    /// docs/differences.md row 94): at the shared clock's 45 s a day, UQM's
    /// 15 would keep its player on the log for over 11 minutes.
    /// </summary>
    public const int Days = 5;

    /// <param name="from">The star whose system the ship left (the Umgah's), whose way to the Ur-Quan is charged at the end.</param>
    /// <param name="fadeLeft">World frames of the fade still to come (0: done, <paramref name="start"/> given).</param>
    /// <param name="start">With the fade done, the day it ended on and the frames into that day.</param>
    internal HypnosisJourney(int from, int fadeLeft, (GameDate Date, int Frames)? start = null)
    {
        if (fadeLeft < 0 || (fadeLeft == 0) != start.HasValue)
            throw new ArgumentException("a journey's fade is done exactly when it has a start");
        From = from;
        FadeLeft = fadeLeft;
        Start = start;
    }

    /// <summary>The star whose system the ship left.</summary>
    public int From { get; }

    /// <summary>World frames left of its player's fade to black (0 once it's done).</summary>
    public int FadeLeft { get; private set; }

    /// <summary>Its fade is done: the ship is gone from everyone else's screens.</summary>
    public bool Faded => FadeLeft == 0;

    /// <summary>Once faded, when it was: the date and the frames into that day (day 0 of the log).</summary>
    public (GameDate Date, int Frames)? Start { get; private set; }

    /// <summary>A world frame of the fade; true on the frame it ends (its start then the clock's now).</summary>
    internal bool FadeFrame(GameClock clock)
    {
        if (Faded || --FadeLeft > 0)
            return false;
        EndFade(clock);
        return true;
    }

    /// <summary>The fade ended at once (its player gone, or a save of it), its start the clock's now.</summary>
    internal void EndFade(GameClock clock)
    {
        FadeLeft = 0;
        Start ??= (new GameDate(clock.Year, clock.Month, clock.Day), clock.FramesIntoDay);
    }

    // Whether the clock has reached a day of the journey (that many days after its start, at its frames into the day).
    private bool Reached(GameClock clock, int day)
    {
        if (Start is not var (date, frames))
            return false;
        var due = date.Plus(day);
        int c = new GameDate(clock.Year, clock.Month, clock.Day).CompareTo(due);
        return c > 0 || c == 0 && clock.FramesIntoDay >= frames;
    }

    /// <summary>How many of the captain's log's entries are shown at the clock's now (none during the fade).</summary>
    public int Entries(GameClock clock) => CaptainsLog.Entries.Count(e => Reached(clock, e.Day));

    /// <summary>Whether its <see cref="Days"/> days have passed on the clock.</summary>
    public bool Over(GameClock clock) => Reached(clock, Days);
}
