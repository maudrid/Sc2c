// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Story;
using Crateris.Core.World;

namespace Crateris.Core.Net;

// The viewer's known spheres (stage 6b item 4, protocol 54; co-op rule 12:
// each player's are sent only to them): sent whole when they change from
// the base's, as the player's id and each race tracked in their copy with
// its known strength and centre. A decoded snapshot holds the viewer's
// alone.
public static partial class SnapshotCodec
{
    private const int PartSpheres = 1024;

    /// <summary>The viewer's known spheres in a snapshot (none without a viewer).</summary>
    internal static PlayerSpheres? SpheresSeen(WorldSnapshot? snapshot, string? viewer) => snapshot?.SpheresOf(viewer);

    private static void WriteSpheres(WireWriter w, PlayerSpheres? spheres)
    {
        if (spheres is null)
        {
            w.Byte(0);
            return;
        }
        w.Byte(1);
        w.String(spheres.Id);
        var known = spheres.KnownSpan;
        w.UInt((ulong)known.Length);
        foreach (var s in known)
        {
            w.Byte((byte)s.Race);
            w.UInt((ulong)s.Strength);
            w.Int(s.X);
            w.Int(s.Y);
        }
    }

    private static IReadOnlyList<PlayerSpheres>? ReadSpheres(ref WireReader r)
    {
        switch (r.Byte())
        {
            case 0:
                return null;
            case 1:
                break;
            default:
                throw new InvalidDataException("Bad known spheres.");
        }
        string id = r.String() ?? throw new InvalidDataException("Known spheres with no player.");
        var known = new RaceSphere[Count(r.UInt(), MostRaces)];
        for (int i = 0; i < known.Length; ++i)
        {
            int race = r.Byte();
            ulong strength = r.UInt();
            long x = r.Int(), y = r.Int();
            if (race >= MostRaces || (i > 0 && race <= known[i - 1].Race) || strength == 0 || strength > ushort.MaxValue
                    || x < short.MinValue || x > short.MaxValue || y < short.MinValue || y > short.MaxValue)
                throw new InvalidDataException("Bad known sphere.");
            known[i] = new RaceSphere(race, (int)strength, (int)x, (int)y);
        }
        return new[] { new PlayerSpheres(id, known) };
    }
}
