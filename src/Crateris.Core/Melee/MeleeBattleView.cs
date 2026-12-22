// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.World;

namespace Crateris.Core.Melee;

/// <summary>
/// A melee's battle as a <see cref="BattleSnapshot"/>, which the battle
/// screen draws and the sounds are heard from as a story battle's (stage 6d
/// item 7). UQM's melee shows one picture whoever flies: the camera between
/// both ships, zooming to keep them in view, the top side's ship in the upper
/// status slot and the bottom's in the lower. So there's one snapshot for
/// everyone: the enemy's place in it is the top side's, and its one fighter
/// the bottom side's (<see cref="Viewer"/>), whose view is the battle's own
/// camera. A side's wreck stands in it while its next ship is picked, and its
/// last ship, gone, once the battle's over.
/// </summary>
public sealed class MeleeBattleView
{
    /// <summary>Who everyone sees the battle as: the bottom side's fighter's id.</summary>
    public const string Viewer = "bottom";

    private sealed class Seen
    {
        public string Ship = "";
        public Starship? Starship;
        public short X, Y;
    }

    private readonly MeleeBattle _melee;
    private readonly int _id;
    private readonly Seen[] _sides = { new(), new() };

    /// <param name="melee">The battle, before its first frame.</param>
    /// <param name="id">Its number, telling it from the melee's others (<see cref="MeleeHost.BattleNumber"/>).</param>
    public MeleeBattleView(MeleeBattle melee, int id)
    {
        _melee = melee;
        _id = id;
    }

    /// <summary>
    /// The battle as its last frame left it, to be taken after every frame:
    /// that frame's sounds with it. Null before the first, no ship in it yet.
    /// </summary>
    public BattleSnapshot? Snapshot()
    {
        for (int side = 0; side < _sides.Length; ++side)
        {
            var seen = _sides[side];
            if (_melee.Sides[side].Flying is { } flying)
                (seen.Ship, seen.Starship) = (flying.Kind.Id(), flying.Ship);
            if (seen.Starship is null)
                return null;
            if (seen.Starship.Ship is { } element)
                (seen.X, seen.Y) = (element.Current.X, element.Current.Y);
        }
        var battle = _melee.Battle;
        var (top, bottom) = (_sides[MeleeBattle.Top], _sides[MeleeBattle.Bottom]);
        return new BattleSnapshot(_id, battle.Size.Width, battle.Size.Height,
            GameWorld.StatusSnapshot(top.Ship, top.Starship!), top.X, top.Y,
            new[] { new BattleFighterSnapshot(Viewer, GameWorld.StatusSnapshot(bottom.Ship, bottom.Starship!), bottom.X, bottom.Y, Followed: true) },
            battle.List.Elements.Where(battle.Drawn).Select(GameWorld.ElementSnapshot).ToList(),
            battle.Camera, battle.StarSeed, BattleSoundFrame.Of(battle) is { } sounds ? new[] { sounds } : null);
    }
}
