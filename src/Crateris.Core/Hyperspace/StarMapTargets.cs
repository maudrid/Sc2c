// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Data;
using Crateris.Core.Uqm;
using Crateris.Core.World;

namespace Crateris.Core.Hyperspace;

/// <summary>What one of the others on the star map is (co-op rule 11).</summary>
public enum StarMapTargetKind
{
    /// <summary>Another player's ship.</summary>
    Player,

    /// <summary>A wreck (a player's ship lost in a battle that's over).</summary>
    Wreck,

    /// <summary>A leaver's container.</summary>
    Container,

    /// <summary>A battle's marker.</summary>
    Battle,
}

/// <summary>
/// One of the others on the star map (co-op rule 11, stage 6b item 7): a
/// key that stays the same while it's on the map (a ship's "player:ID", a
/// container's "container:N", a battle's "battle:N"), what it is, its
/// label (the edge markers' words, <c>EdgeMarkers</c>), the player's id for
/// a ship (null for the others), and its universe place now.
/// </summary>
public sealed record StarMapTarget(string Key, StarMapTargetKind Kind, string Label, string? Player, short X, short Y);

/// <summary>
/// The others a player's star map shows and Tab chooses (co-op rule 11; the
/// plan's questions 17 and 18): the other players, wrecks, containers and
/// battle markers in the map's space, each at its universe place: one in
/// a system (flying there, in orbit, on its surface, in a talk or battle
/// there, docked at the starbase) at its star's place, labelled with the
/// star's name as the edge markers are; one in the other space (QuasiSpace
/// for hyperspace's map, and the other way) isn't on this map. In the
/// snapshot's order: the ships, then the containers, then the battles.
/// </summary>
public static class StarMapTargets
{
    /// <param name="snapshot">The world as the host last sent it.</param>
    /// <param name="me">The viewer's player id (their own ship isn't a target).</param>
    /// <param name="quasiSpace">The map is QuasiSpace's.</param>
    /// <param name="map">The stars (a system's star's place).</param>
    /// <param name="cluster">A star's name in words.</param>
    /// <param name="battleRace">The race's name a battle's marker shows, by its enemy ship's id (none: the id).</param>
    public static List<StarMapTarget> Of(WorldSnapshot snapshot, string me, bool quasiSpace, StarMap map,
        Func<Star, string> cluster, Func<string, string>? battleRace = null)
    {
        var list = new List<StarMapTarget>();
        foreach (var s in snapshot.Ships)
        {
            if (s.Id == me)
                continue;
            var kind = s.Wrecked ? StarMapTargetKind.Wreck : StarMapTargetKind.Player;
            string name = s.Wrecked ? $"{s.Name} (wreck)" : s.Name;
            if (s.SystemStar is int star)
            {
                if (!quasiSpace && At(map, star) is { } st)
                    list.Add(new($"player:{s.Id}", kind, $"{name}: {cluster(st)}", s.Id, st.X, st.Y));
            }
            else if (s.InQuasiSpace == quasiSpace)
                list.Add(new($"player:{s.Id}", kind, name, s.Id, Clamp(s.UniverseX, Units.MaxXUniverse), Clamp(s.UniverseY, Units.MaxYUniverse)));
        }
        foreach (var c in snapshot.Containers ?? Array.Empty<ContainerSnapshot>())
        {
            string name = ContainerName(c);
            if (c.Star is int star)
            {
                if (!quasiSpace && At(map, star) is { } st)
                    list.Add(new($"container:{c.Id}", StarMapTargetKind.Container, $"{name}: {cluster(st)}", null, st.X, st.Y));
            }
            else if (c.Quasi == quasiSpace)
                list.Add(new($"container:{c.Id}", StarMapTargetKind.Container, name, null, Units.LogXToUniverse(c.X), Units.LogYToUniverse(c.Y)));
        }
        if (quasiSpace)
            return list;   // battles are fought in hyperspace and its systems only
        foreach (var b in snapshot.Markers ?? Array.Empty<BattleMarkerSnapshot>())
        {
            string name = $"battle: {battleRace?.Invoke(b.EnemyShip) ?? b.EnemyShip}";
            if (b.Star is int star)
            {
                if (At(map, star) is { } st)
                    list.Add(new($"battle:{b.Id}", StarMapTargetKind.Battle, $"{name}: {cluster(st)}", null, st.X, st.Y));
            }
            else
                list.Add(new($"battle:{b.Id}", StarMapTargetKind.Battle, name, null, Units.LogXToUniverse(b.X), Units.LogYToUniverse(b.Y)));
        }
        return list;
    }

    /// <summary>A container's words (the edge markers' too).</summary>
    public static string ContainerName(ContainerSnapshot c) => $"{c.OwnerName}'s container";

    private static Star? At(StarMap map, int star) => star >= 0 && star < map.Stars.Count ? map.Stars[star] : null;

    private static short Clamp(int v, int most) => (short)Math.Clamp(v, 0, most);
}
