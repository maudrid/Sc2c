// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/melee.c,
// pickmele.c, src/uqm/build.c), Copyright the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Melee;

/// <summary>A ship of a melee's fleet: its slot in the team, which ship, its cost, and its ship in the battle.</summary>
public sealed record MeleeFighter(int Slot, MeleeShip Kind, int Cost, Starship Ship)
{
    /// <summary>Whether the pick screen crosses it out: it died (MeleeShipDeath).</summary>
    public bool CrossedOut => !Ship.Available;

    /// <summary>Whether it's the one in the battle now, or its wreck.</summary>
    public bool Flying => Ship.RaceDesc != null;
}

/// <summary>
/// One side of a melee battle: who has it, its team as it started, and its
/// fleet (race_q), the team's ships in their slots' order without the empty
/// slots.
/// </summary>
public sealed class MeleeBattleSide
{
    internal MeleeBattleSide(int number, MeleeSide setup, IReadOnlyList<MeleeFighter> fleet)
    {
        Number = number;
        Control = setup.Control;
        Team = setup.Team;
        Fleet = fleet;
    }

    /// <summary>Its number in the battle (playerNr): <see cref="MeleeBattle.Bottom"/> or <see cref="MeleeBattle.Top"/>.</summary>
    public int Number { get; }

    /// <summary>Who has it: whoever sends its keys and picks. It can change while the battle goes on (a guest gone).</summary>
    public MeleeControl Control { get; set; }

    public MeleeTeam Team { get; }
    public IReadOnlyList<MeleeFighter> Fleet { get; }

    /// <summary>The ship in a slot, or null for an empty one.</summary>
    public MeleeFighter? this[int slot] => Fleet.FirstOrDefault(f => f.Slot == slot);

    /// <summary>The ship in the battle, or its wreck; null before its first is picked.</summary>
    public MeleeFighter? Flying => Fleet.FirstOrDefault(f => f.Flying);

    /// <summary>What its ships not crossed out cost together: the pick screen's number, falling as each dies.</summary>
    public int Value => Fleet.Where(f => !f.CrossedOut).Sum(f => f.Cost);

    /// <summary>What its fleet cost as the battle started.</summary>
    public int StartingValue => Fleet.Sum(f => f.Cost);

    /// <summary>Whether the computer has it.</summary>
    public bool Computer => Control is MeleeControl.Standard or MeleeControl.Good or MeleeControl.Awesome;
}

/// <summary>
/// A Super Melee battle (StartMelee, melee.c), core only: both teams' fleets
/// built, the planet drawn, and the battle (<see cref="Combat.Battle"/>,
/// <see cref="Battle.Melee"/>) with its picks. Whoever runs it, between
/// frames, answers every side in <see cref="Picking"/> (<see cref="Pick"/>,
/// <see cref="PickRandom"/>; <see cref="MeleePickScreen"/> does), then steps a frame (<see cref="Step"/>), until
/// it's <see cref="Over"/>.
///
/// The sides are numbered as the battle numbers them (playerNr): 0 the
/// bottom's, 1 the top's.
/// </summary>
public sealed class MeleeBattle : IMeleePicks
{
    /// <summary>The setup screen's bottom side, the battle's player 0.</summary>
    public const int Bottom = 0;

    /// <summary>The setup screen's top side, the battle's player 1, first in everything UQM asks both.</summary>
    public const int Top = 1;

    /// <summary>How long UQM's computer looks at the pick screen before it picks (SelectShip_processInput: ONE_SECOND / 2).</summary>
    public static readonly TimeSpan ComputerPickTime = TimeSpan.FromSeconds(0.5);

    private MeleeBattle(Battle battle, byte planet, MeleeBattleSide bottom, MeleeBattleSide top)
    {
        Battle = battle;
        Planet = planet;
        Sides = new[] { bottom, top };
    }

    public Battle Battle { get; }

    /// <summary>The battle's planet's type (load_gravity_well's), for <see cref="IBattleGraphics.Arena"/>.</summary>
    public byte Planet { get; }

    /// <summary>Both sides, by their numbers.</summary>
    public IReadOnlyList<MeleeBattleSide> Sides { get; }

    /// <summary>
    /// StartMelee: a battle from the setup, everything random in it from
    /// <paramref name="seed"/> (UQM's generator, seeded from the clock as
    /// the game starts): the captains' names (FillPickMeleeFrame, the
    /// bottom's fleet first, no two of a fleet's ships of one race with the
    /// same), the planet's type, then the battle's own. It waits for both
    /// sides' first picks. A side without a ship is refused, as UQM's setup
    /// screen refuses to start.
    /// </summary>
    public static MeleeBattle Start(MeleeSetup setup, BattleKit kit, uint seed, BattleZoom zoom = BattleZoom.Smooth,
        List<string>? randomPlaces = null)
    {
        if (setup.Top.Team.IsEmpty || setup.Bottom.Team.IsEmpty)
            throw new ArgumentException("a side has no ships", nameof(setup));
        var random = new BattleRandom(seed) { Places = randomPlaces };
        var bottom = new MeleeBattleSide(Bottom, setup.Bottom, BuildFleet(Bottom, setup.Bottom.Team, kit, random));
        var top = new MeleeBattleSide(Top, setup.Top, BuildFleet(Top, setup.Top.Team, kit, random));
        byte planet = (byte)((ushort)random.Next("StartMelee") % WorldTypes.NumberOfPlanetTypes);
        var battle = Battle.StartMelee(kit.Graphics.Arena(planet),
            new[] { bottom, top }.Select(s => (IReadOnlyList<Starship>)s.Fleet.Select(f => f.Ship).ToArray()).ToArray(), random, zoom);
        return new MeleeBattle(battle, planet, bottom, top);
    }

    /// <summary><see cref="Start(MeleeSetup, BattleKit, uint, BattleZoom, List{string}?)"/>, seeded from this machine's clock: the host's.</summary>
    public static MeleeBattle Start(MeleeSetup setup, BattleKit kit) => Start(setup, kit, unchecked((uint)Environment.TickCount64));

    // MeleeSetup's FillPickMeleeFrame and build.c's Build and NameCaptain.
    private static IReadOnlyList<MeleeFighter> BuildFleet(int side, MeleeTeam team, BattleKit kit, BattleRandom random)
    {
        var fleet = new List<MeleeFighter>();
        for (int slot = 0; slot < MeleeTeam.Slots; ++slot)
        {
            var kind = team[slot];
            if (kind == MeleeShip.None)
                continue;
            var description = kit.Ships[kind.Id()];
            byte name;
            do
                name = (byte)((random.Next("NameCaptain") & (Battle.NumCaptainsNames - 1)) + Battle.CaptainNameOffset);
            while (fleet.Any(f => f.Kind == kind && f.Ship.CaptainsNameIndex == name));
            fleet.Add(new MeleeFighter(slot, kind, description.Cost,
                new Starship(RaceShips.Code(description, kit.Graphics.Views), (short)side, 0, (ushort)description.MaxCrew)
                {
                    CaptainsNameIndex = name,
                    Icons = RaceShips.Icons(description, kit.Graphics.Views),
                }));
        }
        return fleet;
    }

    /// <summary>The sides that must pick a ship before the next frame, in UQM's order (<see cref="Battle.Picking"/>).</summary>
    public IReadOnlyList<int> Picking => Battle.Picking;

    /// <summary>
    /// A side's pick of the ship in a slot: false, and the side still
    /// picking, for an empty slot, a ship crossed out or a side not picking.
    /// </summary>
    public bool Pick(int side, int slot) => Picking.Contains(side) && Sides[side][slot] is { } fighter && Battle.Pick(side, fighter.Ship);

    /// <summary>A side's pick of the pick screen's "?", and the computer's: one of its ships left, at random.</summary>
    public bool PickRandom(int side) => Battle.Pick(side, null);

    // The pick screen's view of it (stage 6d item 5): on the host, a guest's side is picked for elsewhere.
    MeleePicker IMeleePicks.Picker(int side) => Sides[side].Control switch
    {
        MeleeControl.Human => MeleePicker.Here,
        MeleeControl.Guest => MeleePicker.Elsewhere,
        _ => MeleePicker.Computer,
    };
    MeleeTeam IMeleePicks.Team(int side) => Sides[side].Team;
    int IMeleePicks.StartingValue(int side) => Sides[side].StartingValue;
    int IMeleePicks.Value(int side) => Sides[side].Value;
    bool IMeleePicks.CrossedOut(int side, int slot) => Sides[side][slot] is { CrossedOut: true };
    bool IMeleePicks.Pick(int side, int? slot) => slot is int s ? Pick(side, s) : PickRandom(side);

    /// <summary>
    /// A frame: <paramref name="keys"/> gives a side's keys, asked for the
    /// sides the computer hasn't (their ships its AI flies, at the side's
    /// rating). Returns whether the battle goes on.
    /// </summary>
    public bool Step(Func<int, BattleInput> keys) => Battle.Step(ship => Sides[ship.PlayerNr].Control switch
    {
        MeleeControl.Standard => Battle.ComputerIntelligence(ship, CyborgRating.Standard),
        MeleeControl.Good => Battle.ComputerIntelligence(ship, CyborgRating.Good),
        MeleeControl.Awesome => Battle.ComputerIntelligence(ship, CyborgRating.Awesome),
        _ => keys(ship.PlayerNr),
    });

    /// <summary>Whether the battle is over: a side has no ships left (MeleeGameOver), or it was given up (<see cref="Battle.UninitShips"/>).</summary>
    public bool Over => !Battle.InBattle;

    /// <summary>
    /// The only side with ships left once the battle is over; null while it
    /// goes on, when neither has any, or when both have: it was given up.
    /// </summary>
    public MeleeBattleSide? Winner =>
        Over && Sides.Where(s => s.Fleet.Any(f => !f.CrossedOut)).ToList() is [var winner] ? winner : null;
}
