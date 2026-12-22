// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/pickmele.c,
// melee.c, src/uqm/ship.c, tactrans.c), Copyright the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.Combat;

// pickmele.c: a Super Melee battle's picks (stage 6d item 2).
public sealed partial class Battle
{
    /// <summary>
    /// Whether this is a Super Melee battle (SUPER_MELEE): each side picks
    /// its next ship from its fleet (<see cref="Picking"/>,
    /// <see cref="Pick(int, Starship?)"/>), a ship is crossed out
    /// (<see cref="Starship.Available"/>) as it dies, nobody retreats, and
    /// the ships' own code takes its melee paths (the VUX's warp-in, the
    /// Slylandro's dodging).
    /// </summary>
    public bool Melee { get; }

    // The sides to pick before the next frame, in the order UQM asks them,
    // and those that have, till the frame brings their ships in.
    private readonly List<MeleePick> _picking = new();
    private readonly Starship?[] _picked = new Starship?[NumSides];
    private readonly bool[] _answered = new bool[NumSides];

    private readonly record struct MeleePick(int Side, bool AtStart);

    /// <summary>
    /// A Super Melee battle (StartMelee, Battle): the arena set up from
    /// <paramref name="random"/>, which has already drawn the captains'
    /// names and the planet, and both sides to pick their first ships
    /// (GetInitialMeleeStarShips: <see cref="Picking"/>). UQM's arena and a
    /// ship a side at a time; its ships come in with full crews (their
    /// descriptions': <see cref="Starship.CrewLevel"/> 0).
    /// </summary>
    internal static Battle StartMelee(BattleArena arena, IReadOnlyList<IReadOnlyList<Starship>> fleets, BattleRandom random,
        BattleZoom zoom)
    {
        if (fleets.Any(f => f.Count == 0))
            throw new ArgumentException("a side has no ship to fight with");
        if (fleets.Any(f => f.Any(s => s.Armada != null || !s.Available || s.Ship != null || s.RaceDesc != null)))
            throw new ArgumentException("a ship isn't free to fight: in a battle or spent by one");
        return new Battle(arena, fleets, random, zoom, runAwayAllowed: false, size: null, DisplayList.MaxDisplayElements,
            infiniteEnemy: false, lastBattle: false, melee: true);
    }

    /// <summary>
    /// The sides that must pick a ship before the next frame, in the order
    /// UQM asks them: both at the start (side 1 first), then a side whose
    /// dead ship the next frame clears away. Between frames; <see cref="Step"/>
    /// refuses to go on while there's one.
    /// </summary>
    public IReadOnlyList<int> Picking => _picking.Select(p => p.Side).ToArray();

    /// <summary>
    /// A side's pick (SelectShip): <paramref name="ship"/>, or one of those
    /// left at random with null (the "?"). False, changing nothing, for a
    /// ship not in its fleet or crossed out, or a side not picking. The
    /// first two picks bring both ships in once both are made; a later one
    /// comes in in the next frame, where the dead ship's element is.
    /// </summary>
    public bool Pick(int side, Starship? ship)
    {
        if (_stepping)
            throw new InvalidOperationException("a ship is picked between frames");
        int i = _picking.FindIndex(p => p.Side == side);
        if (i < 0 || ship != null && (!ship.Available || !_fleets[side].Contains(ship)))
            return false;
        bool atStart = _picking[i].AtStart;
        _picking.RemoveAt(i);
        _picked[side] = ship;
        _answered[side] = true;
        if (atStart && _picking.Count == 0)
        {
            // GetInitialMeleeStarShips: the random draws for both sides, then each side's ship, side 1's first.
            var draws = DrawMeleePicks();
            var next = new Starship[NumSides];
            for (int s = NumSides - 1; s >= 0; --s)
                next[s] = PickedShip(s, draws);
            for (int s = NumSides - 1; s >= 0; --s)
                if (!SpawnShip(next[s]))
                    throw new InvalidOperationException("no element for a first ship");
        }
        return true;
    }

    // A melee's fleets are the ships it started with.
    private void RefuseInMelee(string what)
    {
        if (Melee)
            throw new InvalidOperationException($"no ship {what} a Super Melee battle: its fleets are those it started with");
    }

    private void StartPicks()
    {
        for (int side = NumSides - 1; side >= 0; --side)
            _picking.Add(new MeleePick(side, AtStart: true));
    }

    // Which sides' new_ship the next frame runs: a dead ship's element whose
    // wait is over. The list is stepped in its order, so a ship dying in the
    // same frame before it (a ship without crew, its life over) is counted
    // out first: with a side out of ships new_ship picks nothing, and the
    // battle ends. (Should one die in the frame some other way first, the
    // pick made isn't used, and is forgotten here.)
    private void FindPicks()
    {
        Array.Clear(_picked);
        Array.Clear(_answered);
        var left = (byte[])BattleCounter.Clone();
        foreach (var e in List.Elements)
        {
            if (e.LifeSpan != 0)
                continue;
            if (e.DeathFunc == (ElementProcess)NewShip)
            {
                if (left[0] != 0 && left[1] != 0)
                    _picking.Add(new MeleePick(e.Parent!.PlayerNr, AtStart: false));
            }
            else if ((e.StateFlags & ElementFlags.PlayerShip) != 0 && e.MassPoints <= MaxShipMass
                     && e.Parent is { RaceDesc.CrewLevel: 0, Available: true } dying
                     && dying.RebirthPending?.Invoke() != true)
                --left[dying.PlayerNr];
        }
    }

    // pickmele.c's GetMeleeStarShips: at every pick a random ship is drawn for each side, picking or not, side 1's
    // first (GetPlayerOrder's order without network play), of those it has left.
    private uint[] DrawMeleePicks()
    {
        var draws = new uint[NumSides];
        for (int side = NumSides - 1; side >= 0; --side)
            draws[side] = (ushort)Random.Next("GetMeleeStarShips") % (uint)BattleCounter[side];
        return draws;
    }

    private Starship PickedShip(int side, uint[] draws)
    {
        if (!_answered[side])
            throw new InvalidOperationException($"side {side} wasn't asked for its ship");
        var ship = _picked[side] ?? _fleets[side].Where(s => s.Available).ElementAt((int)draws[side]);
        _picked[side] = null;
        _answered[side] = false;
        return ship;
    }

    // GetNextStarShip's pick in Super Melee (GetMeleeStarShips in new_ship): none once a side is out of ships.
    private Starship? GetMeleeStarShip(int side) =>
        BattleCounter[0] == 0 || BattleCounter[1] == 0 ? null : PickedShip(side, DrawMeleePicks());
}
