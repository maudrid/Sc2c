// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/save.c PrepareSummary, save.h
// SUMMARY_DESC, MAX_EXCLUSIVE_DEVICES and SAVE_NAME_SIZE, planets/devices.c
// InventoryDevices, planets/solarsys.c GetPlanetOrMoonName),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and
// the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using System.Text.Json.Serialization;
using Crateris.Core.Content;
using Crateris.Core.Data;

namespace Crateris.Core.World;

/// <summary>
/// Where the host's ship is in a save, as PrepareSummary sets
/// SUMMARY_DESC's Activity (save.c:439-458, globdata.h's activities): UQM's
/// LOBYTE (CurrentActivity), with IN_HYPERSPACE made IN_QUASISPACE in
/// QuasiSpace and IN_INTERPLANETARY made IN_STARBASE at the starbase or
/// IN_PLANET_ORBIT in orbit.
/// </summary>
public enum SaveActivity
{
    /// <summary>IN_LAST_BATTLE: from the Sa-Matra's six remnants destroyed (gensam.c:216) to the last battle's end.</summary>
    LastBattle,

    /// <summary>IN_HYPERSPACE.</summary>
    Hyperspace,

    /// <summary>IN_INTERPLANETARY: in a system, out of orbit.</summary>
    Interplanetary,

    /// <summary>IN_QUASISPACE.</summary>
    QuasiSpace,

    /// <summary>IN_PLANET_ORBIT.</summary>
    PlanetOrbit,

    /// <summary>IN_STARBASE: docked at the allied starbase.</summary>
    Starbase,
}

/// <summary>
/// A save's summary (stage 6a item 1): what the save/load screen shows of a
/// save without loading its world, at the head of the save
/// (<see cref="HostSave"/>, right after its version) so it's read alone
/// (<see cref="HostSave.ReadSummary(string)"/>). UQM's SUMMARY_DESC as
/// PrepareSummary fills it (save.c:435-495), from the host's ship as the
/// save has it (a battle's ship as it joined it, a starbase opening's
/// without the visit) and the game: SIS_STATE's fields the port has
/// (<see cref="LogX"/> to <see cref="CaptainName"/>), the activity and its
/// place, the Melnorme credits, the escorts, the devices, the lander's
/// flags with the bomb's bit and the date. And the port's own: the game's
/// id, the save's name, the real time it was saved and the players in it.
/// Kept as data, not drawn text: the save/load screen (stage 6a item 2)
/// draws it as DrawSavegameSummary does (gameopt.c:732-938).
/// </summary>
/// <param name="GameId">The game's id (<see cref="GameWorld.GameId"/>): made at a new game, kept through saves and loads; names its autosave.</param>
/// <param name="Name">The save's name: empty for an unnamed save (the autosaves), at most <see cref="MaxNameBytes"/> UTF-8 bytes.</param>
/// <param name="SavedAt">The real time it was saved (UTC), which orders the autosaves; null when not given (tests).</param>
/// <param name="Players">The names of the players in the save, in its order (the host first).</param>
/// <param name="Activity">Where the host's ship is (<see cref="SaveActivity"/>).</param>
/// <param name="Star">The star whose system the ship is in (the star map's number), null out of every system.</param>
/// <param name="Planet">In a planet's inner system or in orbit, the planet (its index in the system); else null.</param>
/// <param name="Moon">In orbit around a moon, the moon (its index round <paramref name="Planet"/>); else null.</param>
/// <param name="LogX">SIS_STATE's log_x: the ship's place in hyperspace or QuasiSpace (logical units); in a system, its star's.</param>
/// <param name="LogY">SIS_STATE's log_y.</param>
/// <param name="ShipName">SIS_STATE's ShipName, or null for the flagship's UQM name (<see cref="ShipNames.Ship"/>).</param>
/// <param name="CaptainName">SIS_STATE's CommanderName, or null for UQM's (<see cref="ShipNames.Captain"/>).</param>
/// <param name="Crew">SIS_STATE's CrewEnlisted: the crew aboard, not counting the captain.</param>
/// <param name="Fuel">SIS_STATE's FuelOnBoard, in hundredths of a unit.</param>
/// <param name="ResourceUnits">SIS_STATE's ResUnits.</param>
/// <param name="Landers">SIS_STATE's NumLanders.</param>
/// <param name="ElementAmounts">SIS_STATE's ElementAmounts: the minerals by element category (8).</param>
/// <param name="BioData">SIS_STATE's TotalBioMass.</param>
/// <param name="Modules">SIS_STATE's DriveSlots, JetSlots and ModuleSlots.</param>
/// <param name="Credits">MELNORME_CREDIT0/1: the host's ship's own Melnorme credits (each player's own, differences.md row 19).</param>
/// <param name="Fleet">ShipList: the host's fleet (built_ship_q), its ships' races in its order (by their slots).</param>
/// <param name="Devices">DeviceList: the devices aboard, in InventoryDevices' order, at most <see cref="MaxDevices"/>.</param>
/// <param name="Flags">Flags: LANDER_SHIELDS in bits 0-3, the lander's speed, cargo and shot upgrades in bits 4-6, and bit 7 (<see cref="AfterBombInstalled"/>) once CHMMR_BOMB_STATE is 2 or more.</param>
/// <param name="Year">The date: year_index.</param>
/// <param name="Month">month_index, 1 to 12.</param>
/// <param name="Day">day_index.</param>
public sealed record SaveSummary(
    string GameId, string Name, DateTime? SavedAt, List<string> Players,
    SaveActivity Activity, int? Star, int? Planet, int? Moon, int LogX, int LogY,
    string? ShipName, string? CaptainName, int Crew, uint Fuel, uint ResourceUnits, int Landers,
    int[] ElementAmounts, int BioData, ModulesState Modules, uint Credits,
    List<string> Fleet, List<int> Devices, int Flags, int Year, int Month, int Day)
{
    /// <summary>MAX_EXCLUSIVE_DEVICES (save.h): the devices a summary lists, at most.</summary>
    public const int MaxDevices = 16;

    /// <summary>SAVE_NAME_SIZE (save.h) less its terminating zero: a save's name's longest, in UTF-8 bytes.</summary>
    public const int MaxNameBytes = 63;

    /// <summary>AFTER_BOMB_INSTALLED (sis.h): <see cref="Flags"/>' bit for the bomb installed (CHMMR_BOMB_STATE 2 or more).</summary>
    public const int AfterBombInstalled = 1 << 7;

    /// <summary>A game id's longest.</summary>
    public const int MaxGameIdLength = 64;

    /// <summary>TotalElementMass: the minerals aboard.</summary>
    [JsonIgnore]
    public int ElementMass => ElementAmounts?.Sum() ?? 0;

    /// <summary>A new game's id: 32 hexadecimal digits, fresh each time.</summary>
    public static string NewGameId() => Guid.NewGuid().ToString("N");

    /// <summary>
    /// Whether <paramref name="id"/> can be a game's id: 1 to
    /// <see cref="MaxGameIdLength"/> ASCII letters, digits, '-' or '_', so it
    /// can name a file (the game's autosave, <see cref="SaveSlots"/>).
    /// </summary>
    public static bool IsGameId(string? id) =>
        id is { Length: > 0 and <= MaxGameIdLength } && id.All(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-' or '_');

    /// <summary>
    /// A save's name as a summary holds it: the longest start of
    /// <paramref name="name"/> in <see cref="MaxNameBytes"/> UTF-8 bytes,
    /// cut on a whole character (PrepareSummary's strncpy to SAVE_NAME_SIZE
    /// - 1 cuts bytes; the port doesn't split a character); or in
    /// <paramref name="most"/> bytes, for another name cut the same way.
    /// </summary>
    public static string FitName(string name, int most = MaxNameBytes)
    {
        ArgumentNullException.ThrowIfNull(name);
        var fitted = new StringBuilder(name.Length);
        int bytes = 0;
        foreach (var rune in name.EnumerateRunes())
        {
            if (bytes + rune.Utf8SequenceLength > most)
                break;
            bytes += rune.Utf8SequenceLength;
            fitted.Append(rune.ToString());
        }
        return fitted.ToString();
    }

    /// <summary>
    /// What's wrong with a summary as read from a file (a damaged or edited
    /// one), or null if nothing: its id, name, lists, activity and date as
    /// a save makes them.
    /// </summary>
    public string? Problem()
    {
        if (!IsGameId(GameId))
            return "a bad game id";
        if (Name is null || Encoding.UTF8.GetByteCount(Name) > MaxNameBytes)
            return "no name, or one too long";
        if (Players is null || Players.Any(p => p is null))
            return "no players' names";
        if (!Enum.IsDefined(Activity))
            return $"an activity ({(int)Activity}) that isn't one";
        if (ElementAmounts is not { Length: ShipHold.Categories } || Modules is null)
            return "no element amounts or slots";
        if (Fleet is null || Fleet.Count > HostFleet.MaxShips || Fleet.Any(r => r is null))
            return "a bad fleet";
        if (Devices is null || Devices.Count > MaxDevices)
            return "a bad device list";
        if (Month is < 1 or > 12 || Day < 1 || Day > GameClock.DaysInMonth(Month, Year))
            return $"a date {Year}-{Month}-{Day} that isn't a day";
        return null;
    }

    /// <summary>
    /// SS.PlanetName as PrepareSummary leaves it (save.c:446-458), which
    /// DrawSavegameSummary shows for a save in orbit: in a system, the
    /// world's name by GetPlanetOrMoonName (cut to SIS_NAME_SIZE), in a
    /// planet's inner system or orbit; at the last battle, "Sa-Matra". Empty
    /// elsewhere: in hyperspace and QuasiSpace UQM leaves the last name the
    /// ship saw there, and in a system's outer view the last inner system's
    /// (generateName's), which no summary draws, so the port keeps none.
    /// </summary>
    public string PlanetName(Names names, StarMap map)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(map);
        if (Activity == SaveActivity.LastBattle)
            return names.GameString(GameStrings.PlanetNumberBase + 32);   // Sa-Matra
        if (Star is int star && star >= 0 && star < map.Stars.Count && Planet is int planet)
            return names.PlanetOrMoon(map.Stars[star], planet, Moon);
        return "";
    }

    /// <summary>
    /// PrepareSummary on the host's ship as the save holds it
    /// (<paramref name="host"/>), with the game's parts the summary reads:
    /// the story's shared fields (<paramref name="story"/>, the save's), the
    /// fleet, the date and the players. <paramref name="docked"/>: the host
    /// is docked at the starbase (its visit past the opening);
    /// <paramref name="lastBattle"/>: the finale is going on.
    /// </summary>
    internal static SaveSummary Make(
        string gameId, string name, DateTime? savedAt, IEnumerable<HostSave.PlayerState> players, HostSave.PlayerState host,
        Story.StoryRules? rules, IReadOnlyDictionary<string, int>? story, IEnumerable<FleetShip> fleet,
        HostSave.ClockState date, bool docked, bool lastBattle)
    {
        var hold = host.Hold!;
        var ip = host.System;
        bool quasi = host.Quasi is { Side: > 1 };
        // LOBYTE (CurrentActivity), made more exact as PrepareSummary makes it.
        var activity =
            lastBattle ? SaveActivity.LastBattle
            : host.SystemStar is null ? (quasi ? SaveActivity.QuasiSpace : SaveActivity.Hyperspace)
            : docked ? SaveActivity.Starbase
            : ip?.OrbitPlanet is not null ? SaveActivity.PlanetOrbit
            : SaveActivity.Interplanetary;
        int? planet = host.SystemStar is null ? null : ip?.OrbitPlanet ?? ip?.InnerPlanet;
        int? moon = host.SystemStar is null ? null : ip?.OrbitMoon;
        int Field(string field) => story?.GetValueOrDefault(field) ?? 0;
        // InventoryDevices: the shared ones the story has and those the ship holds, in globdata.h's order, 16 at most.
        var devices = rules is null ? new List<int>()
            : rules.Devices.Inventory(Field, (IReadOnlyCollection<int>?)hold.Devices ?? Array.Empty<int>()).Take(MaxDevices).ToList();
        int flags = ((int)hold.Upgrades & 0x7F) | (Field("CHMMR_BOMB_STATE") < 2 ? 0 : AfterBombInstalled);
        var minerals = hold.Minerals is { Length: ShipHold.Categories } m ? m.ToArray() : new int[ShipHold.Categories];
        return new SaveSummary(
            gameId, FitName(name), savedAt, players.Select(p => p.Name).ToList(),
            activity, host.SystemStar, planet, moon, host.Flight.LogX, host.Flight.LogY,
            host.ShipName, host.CaptainName, hold.Crew, host.Flight.Fuel, hold.ResourceUnits, hold.Landers,
            minerals, hold.BioData, host.Modules!, hold.Credits,
            fleet.Select(s => s.Race).Take(HostFleet.MaxShips).ToList(), devices, flags,
            date.Year, date.Month, date.Day);
    }
}
