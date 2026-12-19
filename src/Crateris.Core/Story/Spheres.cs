// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (races.h FLEET_INFO's known_strength
// and known_loc; build.c StartSphereTracking; pstarmap.c UpdateMap),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.Story;

/// <summary>
/// A race's sphere of influence as one player's star map last showed it
/// (FLEET_INFO's known_strength and known_loc, each player's own since
/// stage 6b item 4, co-op rule 12): its strength (in steps of
/// SPHERE_RADIUS_INCREMENT; 0 while the race isn't tracked in that
/// player's copy) and its centre (universe units). The fields hold UQM's
/// types' values: the strength a COUNT (0 to 65,535), the place COORDs.
/// </summary>
public readonly record struct KnownSphere(int Strength, int X, int Y)
{
    /// <summary>Whether the race is tracked (known_strength not 0: shown on the map). Not saved: it's the strength's.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Tracked => Strength != 0;

    /// <summary>Why this can't be a FLEET_INFO's known values (a field outside its type), or null if it can.</summary>
    internal string? Invalid() =>
        Strength is < 0 or > ushort.MaxValue ? $"its strength is {Strength}, not 0 to {ushort.MaxValue}"
        : X is < short.MinValue or > short.MaxValue || Y is < short.MinValue or > short.MaxValue ? $"its place {X}:{Y} isn't a COORD's"
        : null;
}

/// <summary>
/// A race's sphere as it goes on the wire (stage 6b item 4, protocol 54,
/// in place of stage 3c's KnownFleet): the race (races.h's number), the
/// strength and the centre. The story part carries each tracked race's
/// actual sphere (<see cref="StorySnapshot.Spheres"/>, the strength 0 for
/// one gone), and each player is sent their own known ones
/// (<see cref="PlayerSpheres"/>, the strength at least 1).
/// </summary>
public readonly record struct RaceSphere(int Race, int Strength, int X, int Y);

/// <summary>
/// One player's known spheres (co-op rule 12: kept by the host, saved with
/// the player, sent only to them): the races tracked in their copy, in
/// races.h's order, each at the strength and centre their map last showed
/// (<see cref="StoryState.KnownSpheres(string)"/>). Equal by value.
/// </summary>
public sealed class PlayerSpheres : IEquatable<PlayerSpheres>
{
    private readonly RaceSphere[] _known;

    public PlayerSpheres(string id, IEnumerable<RaceSphere> known)
    {
        Id = id;
        _known = known.ToArray();
    }

    /// <summary>The player's id.</summary>
    public string Id { get; }

    /// <summary>The races tracked in the player's copy, in races.h's order, each at its known strength (1 or more) and centre.</summary>
    public IReadOnlyList<RaceSphere> Known => _known;

    internal ReadOnlySpan<RaceSphere> KnownSpan => _known;

    /// <summary>The player's known sphere of a race (strength 0 if it isn't tracked in their copy).</summary>
    public KnownSphere Of(int race)
    {
        foreach (var s in _known)
            if (s.Race == race)
                return new KnownSphere(s.Strength, s.X, s.Y);
        return default;
    }

    public bool Equals(PlayerSpheres? other) =>
        other is not null && (ReferenceEquals(this, other) || (Id == other.Id && _known.AsSpan().SequenceEqual(other._known)));

    public override bool Equals(object? obj) => Equals(obj as PlayerSpheres);

    public override int GetHashCode()
    {
        var h = new HashCode();
        h.Add(Id);
        foreach (var s in _known)
            h.Add(s);
        return h.ToHashCode();
    }
}
