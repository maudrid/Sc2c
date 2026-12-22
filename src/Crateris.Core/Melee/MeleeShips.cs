// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/meleeship.h;
// src/uqm/master.c LoadMasterShipList), Copyright Paul Reiche, Fred Ford
// and Toys for Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;

namespace Crateris.Core.Melee;

/// <summary>
/// The ships of Super Melee (meleeship.h's MeleeShip), by the numbers its
/// team files have: the order of the races' names, which is the ship pick's
/// and UQM's master ship list's (master.c sorts it by them).
/// </summary>
public enum MeleeShip : byte
{
    Androsynth, Arilou, Chenjesu, Chmmr, Druuge, Earthling, Ilwrath, KohrAh, Melnorme, Mmrnmhrm, Mycon, Orz, Pkunk,
    Shofixti, Slylandro, Spathi, Supox, Syreen, Thraddash, Umgah, UrQuan, Utwig, Vux, Yehat, ZoqFotPik,
    /// <summary>MELEE_NONE: an empty slot.</summary>
    None = 255,
}

/// <summary>The melee ships' descriptions: each one's id in data/ships.json, and its cost.</summary>
public static class MeleeShips
{
    /// <summary>NUM_MELEE_SHIPS.</summary>
    public const int Count = 25;

    private static readonly string[] Ids =
    {
        "androsyn", "arilou", "chenjesu", "chmmr", "druuge", "human", "ilwrath", "blackurq", "melnorme", "mmrnmhrm", "mycon", "orz", "pkunk",
        "shofixti", "slylandr", "spathi", "supox", "syreen", "thradd", "umgah", "urquan", "utwig", "vux", "yehat", "zoqfot",
    };

    /// <summary>Every ship, in order.</summary>
    public static readonly IReadOnlyList<MeleeShip> All = Enumerable.Range(0, Count).Select(i => (MeleeShip)i).ToArray();

    /// <summary>MeleeShip_valid: a ship, or an empty slot.</summary>
    public static bool IsValid(MeleeShip ship) => (int)ship < Count || ship == MeleeShip.None;

    /// <summary>A ship's id in data/ships.json (<see cref="ShipDescriptions"/>); an empty slot has none.</summary>
    public static string Id(this MeleeShip ship) => (int)ship < Count
        ? Ids[(int)ship] : throw new ArgumentOutOfRangeException(nameof(ship), ship, "not a ship");

    /// <summary>The ship with an id in data/ships.json, or null for one that isn't in Super Melee.</summary>
    public static MeleeShip? Of(string id) => Array.IndexOf(Ids, id) is >= 0 and var i ? (MeleeShip)i : null;

    /// <summary>GetShipValue: a ship's cost, an empty slot's 0.</summary>
    public static int Cost(this MeleeShip ship, ShipDescriptions ships) => ship == MeleeShip.None ? 0 : ships[ship.Id()].Cost;
}
