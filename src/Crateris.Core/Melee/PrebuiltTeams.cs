// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// The teams are The Ur-Quan Masters 0.8.0's (src/uqm/supermelee/loadmele.c
// InitPreBuilt), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
// 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using static Crateris.Core.Melee.MeleeShip;

namespace Crateris.Core.Melee;

/// <summary>
/// The teams Super Melee comes with (InitPreBuilt), which Load lists before
/// the player's own and the default setup flies (the first two). The first
/// five's names are the content's game strings (MELEE_STRING_BASE + 4 to
/// + 8), the rest's in UQM's source.
/// </summary>
public static class PrebuiltTeams
{
    /// <summary>PREBUILT_COUNT.</summary>
    public const int Count = 15;

    /// <summary>The teams, in Load's order.</summary>
    public static IReadOnlyList<MeleeTeam> All(GameStrings strings) => new[]
    {
        MeleeTeam.Of(strings[GameStrings.MeleeBase + 4],
            Androsynth, Chmmr, Druuge, UrQuan, Melnorme, Orz, Spathi, Syreen, Utwig),
        MeleeTeam.Of(strings[GameStrings.MeleeBase + 5],
            Arilou, Chenjesu, Earthling, KohrAh, Mycon, Yehat, Pkunk, Supox, Thraddash, ZoqFotPik, Shofixti),
        MeleeTeam.Of(strings[GameStrings.MeleeBase + 6],
            Androsynth, Chmmr, Druuge, Melnorme, Earthling, KohrAh, Supox, Orz, Spathi, Ilwrath, Vux),
        MeleeTeam.Of(strings[GameStrings.MeleeBase + 7],
            Chenjesu, Chenjesu, Chmmr, Chmmr, KohrAh, KohrAh, UrQuan, UrQuan, Utwig, Utwig),
        MeleeTeam.Of(strings[GameStrings.MeleeBase + 8],
            UrQuan, Chenjesu, Mycon, Syreen, ZoqFotPik, Shofixti, Earthling, KohrAh, Melnorme, Druuge, Pkunk, Orz),
        MeleeTeam.Of("Ford's Fighters",
            Chmmr, ZoqFotPik, Melnorme, Supox, Utwig, Umgah),
        MeleeTeam.Of("Leyland's Lashers",
            Androsynth, Earthling, Mycon, Orz, UrQuan),
        MeleeTeam.Of("The Gregorizers 200",
            Androsynth, Chmmr, Druuge, Melnorme, Earthling, KohrAh, Supox, Orz, Pkunk, Spathi),
        MeleeTeam.Of("300 point Armada!",
            Androsynth, Chmmr, Chenjesu, Druuge, Earthling, KohrAh, Melnorme, Mycon, Orz, Pkunk, Spathi, Supox,
            UrQuan, Yehat),
        MeleeTeam.Of("Little Dudes with Attitudes",
            Umgah, Thraddash, Shofixti, Earthling, Vux, ZoqFotPik),
        MeleeTeam.Of("New Alliance Ships",
            Arilou, Chmmr, Earthling, Orz, Pkunk, Shofixti, Supox, Syreen, Utwig, ZoqFotPik, Yehat, Druuge, Thraddash,
            Spathi),
        MeleeTeam.Of("Old Alliance Ships",
            Arilou, Chenjesu, Earthling, Mmrnmhrm, Shofixti, Syreen, Yehat),
        MeleeTeam.Of("Old Hierarchy Ships",
            Androsynth, Ilwrath, Mycon, Spathi, Umgah, UrQuan, Vux),
        MeleeTeam.Of("Star Control 1",
            Androsynth, Arilou, Chenjesu, Earthling, Ilwrath, Mmrnmhrm, Mycon, Shofixti, Spathi, Syreen, Umgah,
            UrQuan, Vux, Yehat),
        MeleeTeam.Of("Star Control 2",
            Chmmr, Druuge, KohrAh, Melnorme, Orz, Pkunk, Slylandro, Supox, Thraddash, Utwig, ZoqFotPik, ZoqFotPik,
            ZoqFotPik, ZoqFotPik),
    };
}
