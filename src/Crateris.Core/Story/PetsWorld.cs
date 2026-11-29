// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/planets/generate/genpet.c:
// GenerateTalkingPet_generateOrbital and ZapToUrquanEncounter), Copyright
// Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM
// contributors, under the GNU GPL 2 or later.

using Crateris.Core.Uqm;

namespace Crateris.Core.Story;

/// <summary>What orbiting the Umgah's world starts first (genpet.c's generateOrbital, before its talk's end).</summary>
public enum PetsWorldStart
{
    /// <summary>No talk: the orbit (the Pet taken, the Umgah gone and not its zombies: their ruins).</summary>
    Orbit,

    /// <summary>The Umgah's own talk, their endless fleet there (they live and aren't the Pet's zombies).</summary>
    Umgah,

    /// <summary>The Talking Pet's talk with its 10 zombies' ships there (the Umgah live as its zombies).</summary>
    Zombies,

    /// <summary>No first talk (the Umgah gone): straight to what follows it (<see cref="PetsWorldAfter"/>).</summary>
    None,
}

/// <summary>What follows the first talk (and its battle) at the Umgah's world (genpet.c:117-137).</summary>
public enum PetsWorldAfter
{
    /// <summary>Nothing: the ship by the world, out of orbit.</summary>
    Nothing,

    /// <summary>The hypnotised captain taken to the Ur-Quan (ZapToUrquanEncounter).</summary>
    Zap,

    /// <summary>The Talking Pet's talk with no ships there: its deal (the zombies beaten, or the Umgah gone).</summary>
    PetTalk,
}

/// <summary>
/// The Talking Pet's half of genpet.c (the stage 3c plan's item 10): what
/// orbiting the Umgah's world (TALKING_PET_DEFINED's first planet) starts,
/// what follows its talk, and the jump to the Ur-Quan (ZapToUrquanEncounter:
/// the ship moved to the Ur-Quan at (5288, 4892), the fuel for the way
/// charged and, under 5 units, topped up to a random 5 to 9, 15 days lost (UQM's; the port's journey is 5, HypnosisJourney.Days):
/// in the game the hypnotised ship's own journey, World.HypnosisJourney).
/// Pure: <c>get</c> reads the story as UQM's one ship sees it (the
/// answering ship's PLAYER_HYPNOTIZED among it), <c>umgahLive</c> is
/// StartSphereTracking (UMGAH_SHIP), asked where and as often as genpet.c
/// asks it. Checked against UQM's own (tests/golden/pet-world.json).
/// </summary>
public static class PetsWorld
{
    /// <summary>The Ur-Quan's encounter's place (ZapToUrquanEncounter's loc_pt), universe units.</summary>
    public const short UrquanX = 5288, UrquanY = 4892;

    /// <summary>LOST_DAYS: the days the hypnotised captain loses.</summary>
    public const int LostDays = 15;

    /// <summary>The zombies' ships cloned at the world (CloneShipFragment 10 times, crew_level 0: the race's own).</summary>
    public const int ZombieShips = 10;

    /// <summary>FUEL_TANK_SCALE: a unit of fuel.</summary>
    private const int FuelTankScale = 100;

    /// <summary>
    /// generateOrbital's test and its first talk: the orbit unless the Umgah
    /// are the Pet's zombies, the Pet isn't taken, or the Umgah live (asked
    /// last, as UQM's || asks it); then the Umgah's talk or the zombies' while
    /// they live (asked again), or none.
    /// </summary>
    public static PetsWorldStart Start(Func<string, int> get, Func<bool> umgahLive)
    {
        bool zombies = get("UMGAH_ZOMBIE_BLOBBIES") != 0;
        if (!(zombies || get("TALKING_PET") == 0 || umgahLive()))
            return PetsWorldStart.Orbit;
        if (!umgahLive())
            return PetsWorldStart.None;
        return zombies ? PetsWorldStart.Zombies : PetsWorldStart.Umgah;
    }

    /// <summary>
    /// After the first talk and its battle (or with none): the jump while
    /// the captain is hypnotised (PLAYER_HYPNOTIZED, the answering ship's);
    /// the Pet's talk if its zombies have no ship left (<paramref name="survivors"/>:
    /// npc_built_ship_q not empty) or the Umgah are gone (asked last);
    /// else nothing.
    /// </summary>
    public static PetsWorldAfter After(Func<string, int> get, bool survivors, Func<bool> umgahLive)
    {
        if (get("PLAYER_HYPNOTIZED") != 0)
            return PetsWorldAfter.Zap;
        if (get("UMGAH_ZOMBIE_BLOBBIES") != 0 && !survivors)
            return PetsWorldAfter.PetTalk;
        return !umgahLive() ? PetsWorldAfter.PetTalk : PetsWorldAfter.Nothing;
    }

    /// <summary>
    /// The jump's fuel (ZapToUrquanEncounter, after the days): the way from
    /// the star (<paramref name="starX"/>, <paramref name="starY"/>) to the
    /// Ur-Quan charged (its distance, square_root's, and half a unit:
    /// <see cref="Charged"/>), as DeltaSISGauges takes it (down to 0); then,
    /// under 5 units, topped up to (5 + <paramref name="random"/> % 5) units
    /// (TFB_Random's, asked only then), as DeltaSISGauges gives it (up to
    /// the tanks' <paramref name="capacity"/>). The fuel after it, the
    /// top-up's delta (null where none) and the random number drawn (null
    /// where none).
    /// </summary>
    public static (uint Fuel, int? TopUp, uint? Random) Fuel(int starX, int starY, uint fuel, uint capacity, Func<uint> random)
    {
        int charged = Charged(starX, starY);
        fuel = fuel <= (uint)charged ? 0 : fuel - (uint)charged;
        if (fuel >= 5 * FuelTankScale)
            return (fuel, null, null);
        uint r = random();
        int topUp = (int)(5 + (ushort)r % 5) * FuelTankScale - (int)fuel;
        long after = fuel + (long)topUp;
        return ((uint)Math.Min(after, capacity), topUp, r);
    }

    /// <summary>The fuel the way to the Ur-Quan costs from a star (its distance, square_root's, and FUEL_TANK_SCALE / 2), 1/100 units.</summary>
    public static int Charged(int starX, int starY)
    {
        // SIZE dx, dy: 16-bit, squared as longs.
        short dx = (short)(starX - UrquanX), dy = (short)(starY - UrquanY);
        return (short)(UqmMath.SquareRoot((uint)((long)dx * dx + (long)dy * dy)) + (FuelTankScale >> 1));
    }
}
