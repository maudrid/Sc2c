// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>For the tests that play a starbase visit's talks through: a client hears each talk's last words out before what follows it.</summary>
internal static class ClosingLines
{
    /// <summary>The replier of every visit held at its talk's closing lines has gone through them; how many were.</summary>
    public static int Hear(this GameWorld world)
    {
        int heard = 0;
        foreach (var v in world.Players.Select(p => p.Ship.Visit).Append(world.Visit).OfType<StarbaseVisit>().Distinct().ToList())
            if (v.Step == VisitStep.StoryClosing && world.StoryClosingDone(v.Replier.Id, v.Round))
                ++heard;
        return heard;
    }
}
