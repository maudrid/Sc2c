// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Session;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

internal static class HostSessions
{
    /// <summary>The new game without its Earthling cruiser, so the host's battles are the flagship's with no pick to make.</summary>
    public static HostSession Alone(this HostSession host)
    {
        if (host.World.Story is { } story)
            host.World.Fleet.Restore(story.Rules, Array.Empty<FleetShip>());
        return host;
    }
}
