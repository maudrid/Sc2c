// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/planets/pstarmap.c: the star
// map's opening, its Enter setting the autopilot and its closing),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and the
// UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Net;
using Crateris.Core.Uqm;

namespace Crateris.Core.World;

/// <summary>What a star map message says (<see cref="StarMapMessage"/>); its byte on the wire.</summary>
public enum StarMapMessageKind : byte
{
    /// <summary>The player's map opened (StarMap's start: UpdateMap outside QuasiSpace, the spheres' update, 6b item 4's).</summary>
    Opened = 1,
    /// <summary>The player's map closed (StarMap's end: from orbit, an autopilot set leaves orbit, planets.c:413-438).</summary>
    Closed = 2,
    /// <summary>The autopilot set to a point of the ship's space (the map's Enter; the ship's own place a clear).</summary>
    Set = 3,
    /// <summary>The autopilot cleared, as the player's own choice.</summary>
    Clear = 4,
}

/// <summary>
/// A player's star map message to the host (stage 6b item 2, protocol 53;
/// co-op rules 10 and 12): the map opened or closed, the autopilot set to
/// a point (universe units, 0 to MAX_X_UNIVERSE and MAX_Y_UNIVERSE) or
/// cleared. Reliable, in order, with the load's number beside it (the RPC's
/// argument, as every guest message since protocol 51). The host checks
/// each (<see cref="GameWorld.OnStarMap"/>).
/// </summary>
public sealed record StarMapMessage
{
    public StarMapMessageKind Kind { get; }

    /// <summary>The point a <see cref="StarMapMessageKind.Set"/> sets (0, 0 for the other kinds).</summary>
    public short X { get; }

    /// <inheritdoc cref="X"/>
    public short Y { get; }

    private StarMapMessage(StarMapMessageKind kind, short x = 0, short y = 0) => (Kind, X, Y) = (kind, x, y);

    public static readonly StarMapMessage Opened = new(StarMapMessageKind.Opened);
    public static readonly StarMapMessage Closed = new(StarMapMessageKind.Closed);
    public static readonly StarMapMessage Clear = new(StarMapMessageKind.Clear);

    /// <summary>The autopilot set to (<paramref name="x"/>, <paramref name="y"/>); ArgumentOutOfRangeException outside the universe.</summary>
    public static StarMapMessage Set(int x, int y) =>
        InUniverse(x, y) ? new(StarMapMessageKind.Set, (short)x, (short)y)
            : throw new ArgumentOutOfRangeException(nameof(x), $"{x}:{y} is outside the universe (0 to {Units.MaxXUniverse}:{Units.MaxYUniverse})");

    /// <summary>Whether a point is in the universe, as an autopilot's must be (0 to MAX_X_UNIVERSE and MAX_Y_UNIVERSE).</summary>
    public static bool InUniverse(int x, int y) => x is >= 0 and <= Units.MaxXUniverse && y is >= 0 and <= Units.MaxYUniverse;

    /// <summary>The message as bytes: its kind, then for a set its point (two numbers).</summary>
    public byte[] Encode()
    {
        var w = new WireWriter(8);
        w.Byte((byte)Kind);
        if (Kind == StarMapMessageKind.Set)
        {
            w.UInt((ulong)X);
            w.UInt((ulong)Y);
        }
        return w.Written.ToArray();
    }

    /// <summary>A message from its bytes; a bad one (an unknown kind, a point outside the universe, bytes left over) is an <see cref="InvalidDataException"/>.</summary>
    public static StarMapMessage Decode(ReadOnlySpan<byte> data)
    {
        var r = new WireReader(data);
        var kind = (StarMapMessageKind)r.Byte();
        StarMapMessage message;
        switch (kind)
        {
            case StarMapMessageKind.Opened:
                message = Opened;
                break;
            case StarMapMessageKind.Closed:
                message = Closed;
                break;
            case StarMapMessageKind.Clear:
                message = Clear;
                break;
            case StarMapMessageKind.Set:
                ulong x = r.UInt(), y = r.UInt();
                if (x > Units.MaxXUniverse || y > Units.MaxYUniverse)
                    throw new InvalidDataException("A star map message's point is outside the universe.");
                message = new(StarMapMessageKind.Set, (short)x, (short)y);
                break;
            default:
                throw new InvalidDataException("Bad star map message.");
        }
        if (!r.AtEnd)
            throw new InvalidDataException("A star map message has bytes after its end.");
        return message;
    }

    public override string ToString() => Kind switch
    {
        StarMapMessageKind.Opened => "the star map opened",
        StarMapMessageKind.Closed => "the star map closed",
        StarMapMessageKind.Clear => "the autopilot cleared",
        _ => $"the autopilot set to {X}:{Y}",
    };
}
