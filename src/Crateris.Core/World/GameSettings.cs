// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Data;

namespace Crateris.Core.World;

/// <summary>
/// Host settings. Every number the design leaves open is a setting here,
/// with a placeholder default to be tuned by playtesting.
/// </summary>
public sealed record GameSettings
{
    /// <summary>Most players in one game, the host included.</summary>
    public int MaxPlayers { get; init; } = DefaultMaxPlayers;

    /// <summary><see cref="MaxPlayers"/>' default.</summary>
    public const int DefaultMaxPlayers = 4;

    /// <summary>
    /// Constant clock rate (docs/differences.md row 1). Placeholder until
    /// playtesting sets it: slower than UQM's interplanetary 30 s a day, as
    /// this clock also runs where UQM's stops (battles, talks, orbit,
    /// planets, the starbase).
    /// </summary>
    public double SecondsPerGameDay { get; init; } = 45;

    /// <summary>
    /// Real seconds between hyperspace encounter rolls (docs/differences.md
    /// row 67): each player in hyperspace rolls on this beat, not on the
    /// clock's days, so the encounters come as often as UQM's whatever the
    /// day's length. UQM rolls once a day, and a day in its hyperspace is 5 s
    /// (HYPERSPACE_CLOCK_RATE).
    /// </summary>
    public double SecondsPerEncounterRoll { get; init; } = 5;

    /// <summary>
    /// Frames between a client pressing a key and the host applying it, like
    /// UQM's netplay input delay (default 2 frames, about 83 ms).
    /// </summary>
    public int InputDelayFrames { get; init; } = 2;

    /// <summary>
    /// A new guest's escort, its kit. Placeholder: the flagship's starting
    /// drives, one fuel tank, 10 fuel, 10 crew, and for landing one lander
    /// and one storage bay (stage 2b, decision 6); it holds 10 crew of its
    /// own (stage 3, decision 10; more with the crew pods it buys,
    /// <see cref="EscortCaps"/>); and for battle a gun in the nose, as a new
    /// flagship has (stage 4, decision 3: <see cref="ShipLoadout.Guns"/>,
    /// in the weapon slots in UQM's firing order).
    /// </summary>
    public ShipLoadout EscortLoadout { get; init; } = new(Thrusters: 2, Jets: 2, FuelTanks: 1,
        HighEfficiencyTanks: 0, Crew: 10, Fuel: 1000, Landers: 1, StorageBays: 1, CrewCapacity: 10, Guns: 1);

    /// <summary>
    /// The most of the flagship's crew pods, fuel tanks, thrusters and
    /// turning jets an escort may hold (the escorts' upgrades, the owner,
    /// 2026-11-13: each capped below the flagship), its kit's counted:
    /// outfitting sells it more only below these. Placeholders, to be tuned
    /// in playtesting: thrusters 8, turning jets 6, fuel tanks 4, crew pods
    /// 2.
    /// </summary>
    public EscortCaps EscortCaps { get; init; } = new();

    /// <summary>
    /// A new guest's escort's name, until they rename it (stage 3, decision
    /// 10); cut to UQM's 15 bytes. Placeholder.
    /// </summary>
    public string EscortShipName { get; init; } = "Wayfarer";

    /// <summary>
    /// A battle's arena, UQM's times this each way (stage 4, decision 4):
    /// from 1 (UQM's own, as the traces run) to
    /// <see cref="Combat.ArenaSize.MaxScale"/>. Four ships have room at 1.5;
    /// UQM's camera, out to its 4x, then shows a third of the arena each
    /// way. In an arena bigger than UQM's, contact is tested across the
    /// seam (decision 5).
    /// </summary>
    public double BattleArenaScale { get; init; } = 1.5;

    /// <summary>
    /// The most elements a battle holds at once (UQM's MAX_DISPLAY_ELEMENTS
    /// is 150, for two ships): a shot fired with the list full isn't.
    /// At least UQM's. Placeholder: twice UQM's, for up to four players'
    /// ships and the enemy's.
    /// </summary>
    public int BattleMaxElements { get; init; } = 2 * Combat.DisplayList.MaxDisplayElements;

    /// <summary>
    /// How near a battle's marker a ship must fly to join the battle (stage
    /// 4, decision 6), in pixels of the screen it's on: hyperspace's, or its
    /// system's view at the zoom it's at. Placeholder.
    /// </summary>
    public int BattleMarkerReach { get; init; } = 8;

    /// <summary>The most <see cref="BattleMaxElements"/> may be.</summary>
    public const int MostBattleElements = 1000;

    /// <summary>Refuses battle settings out of range (the arena's scale, the list's size, the markers' reach).</summary>
    public void CheckBattle()
    {
        _ = Combat.ArenaSize.Scaled(BattleArenaScale);
        if (BattleMaxElements < Combat.DisplayList.MaxDisplayElements || BattleMaxElements > MostBattleElements)
            throw new ArgumentOutOfRangeException(nameof(BattleMaxElements),
                $"a battle's list of {BattleMaxElements} elements isn't from UQM's {Combat.DisplayList.MaxDisplayElements} to {MostBattleElements}");
        if (BattleMarkerReach is < 1 or > MostBattleMarkerReach)
            throw new ArgumentOutOfRangeException(nameof(BattleMarkerReach),
                $"a battle marker's reach of {BattleMarkerReach} pixels isn't from 1 to {MostBattleMarkerReach}");
    }

    /// <summary>
    /// The most groups of alien ships in hyperspace at once, for the whole
    /// game (stage 3b, decision 3): UQM's MAX_ENCOUNTERS, 16. A roll
    /// that hits with the list full adds none.
    /// </summary>
    public int MaxHyperspaceEncounters { get; init; } = 16;

    /// <summary>The most <see cref="MaxHyperspaceEncounters"/> may be.</summary>
    public const int MostHyperspaceEncounters = 64;

    /// <summary>Refuses an encounters' cap out of range: from 1 to <see cref="MostHyperspaceEncounters"/>.</summary>
    public void CheckEncounters()
    {
        if (MaxHyperspaceEncounters is < 1 or > MostHyperspaceEncounters)
            throw new ArgumentOutOfRangeException(nameof(MaxHyperspaceEncounters),
                $"a cap of {MaxHyperspaceEncounters} hyperspace encounters isn't from 1 to {MostHyperspaceEncounters}");
    }

    /// <summary>The most <see cref="MaxPlayers"/> may be.</summary>
    public const int MostPlayers = 64;

    /// <summary>The most seconds a game day (<see cref="SecondsPerGameDay"/>) or an encounter roll's beat may be: a real day.</summary>
    public const double MostSeconds = 86400;

    /// <summary>The most <see cref="InputDelayFrames"/> may be: five seconds.</summary>
    public const int MostInputDelayFrames = 120;

    /// <summary>
    /// Refuses the number settings out of range (audit finding F60, for a
    /// save's): players from 1 to <see cref="MostPlayers"/>, a game day and
    /// the encounter rolls' beat above 0 and at most <see cref="MostSeconds"/>
    /// (not NaN nor infinite), the input delay from 0 to
    /// <see cref="MostInputDelayFrames"/>.
    /// </summary>
    public void CheckNumbers()
    {
        if (MaxPlayers is < 1 or > MostPlayers)
            throw new ArgumentOutOfRangeException(nameof(MaxPlayers), $"{MaxPlayers} players isn't from 1 to {MostPlayers}");
        foreach (var (name, seconds) in new[] { (nameof(SecondsPerGameDay), SecondsPerGameDay), (nameof(SecondsPerEncounterRoll), SecondsPerEncounterRoll) })
            if (!(seconds > 0 && seconds <= MostSeconds))
                throw new ArgumentOutOfRangeException(name, $"{seconds} seconds isn't above 0 and at most {MostSeconds}");
        if (InputDelayFrames is < 0 or > MostInputDelayFrames)
            throw new ArgumentOutOfRangeException(nameof(InputDelayFrames),
                $"an input delay of {InputDelayFrames} frames isn't from 0 to {MostInputDelayFrames}");
    }

    /// <summary>The most <see cref="BattleMarkerReach"/> may be.</summary>
    public const int MostBattleMarkerReach = 64;

    /// <summary>
    /// How long a spawner's portal stays open after its user has gone
    /// through it, for the others to follow (the stage 3c plan's question 7,
    /// item 9), in seconds. UQM's closes as its one ship goes through.
    /// Placeholder: 5.
    /// </summary>
    public double PortalCloseSeconds { get; init; } = 5;

    /// <summary>The most <see cref="PortalCloseSeconds"/> may be.</summary>
    public const double MostPortalCloseSeconds = 600;

    /// <summary>Refuses a portal's closing time out of range: from 0 to <see cref="MostPortalCloseSeconds"/>.</summary>
    public void CheckPortal()
    {
        if (double.IsNaN(PortalCloseSeconds) || PortalCloseSeconds is < 0 or > MostPortalCloseSeconds)
            throw new ArgumentOutOfRangeException(nameof(PortalCloseSeconds),
                $"a spawner's portal closing {PortalCloseSeconds} seconds after its user goes through isn't from 0 to {MostPortalCloseSeconds}");
    }
}

/// <summary>
/// The most of each of the flagship's modules an escort may hold
/// (<see cref="GameSettings.EscortCaps"/>), below the flagship's: fusion
/// thrusters (at most 10 of 11 drive slots), turning jets (7 of 8 jet
/// slots), fuel tanks and crew pods (15 of 16 module slots). The kit's count toward them. An escort past one (the host
/// lowered it) keeps what it has and may sell, but buys no more.
/// </summary>
public sealed record EscortCaps(int Thrusters = 8, int Jets = 6, int FuelTanks = 4, int CrewPods = 2)
{
    /// <summary>The most an escort may hold of a module; <see cref="int.MaxValue"/> for one not capped here.</summary>
    public int For(byte piece) => piece switch
    {
        ShipModules.FusionThruster => Thrusters,
        ShipModules.TurningJets => Jets,
        ShipModules.FuelTank => FuelTanks,
        ShipModules.CrewPod => CrewPods,
        _ => int.MaxValue,
    };

    /// <summary>Refuses caps out of range: each from 0 to one less than the slots its module goes in (below the flagship, which may fill them).</summary>
    public void Check()
    {
        foreach (var (name, cap, slots) in new[]
                 {
                     ("thrusters", Thrusters, ShipModules.DriveSlotCount), ("turning jets", Jets, ShipModules.JetSlotCount),
                     ("fuel tanks", FuelTanks, ShipModules.ModuleSlotCount), ("crew pods", CrewPods, ShipModules.ModuleSlotCount),
                 })
            if (cap < 0 || cap >= slots)
                throw new ArgumentOutOfRangeException(nameof(EscortCaps),
                    $"an escort's most {name}, {cap}, isn't from 0 to {slots - 1} (below the flagship's {slots})");
    }
}
