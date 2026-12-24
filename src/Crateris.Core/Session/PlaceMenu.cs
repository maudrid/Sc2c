// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>
/// The menu shown where a ship stopped at a wreck with something else in
/// the same place (the owner, 2026-12-24): each wreck to rescue, what else
/// is there to go to (a world, the starbase, a star, a portal, a battle),
/// and last, flying on. Up and Down move, wrapping; Enter chooses; Esc flies
/// on. The host keeps the ship there meanwhile
/// (<see cref="GameWorld.ChoosePlace"/>).
/// </summary>
public sealed class PlaceMenu
{
    // The wrecks this player has just given crew to: gone from the menu before a snapshot shows them flying.
    private readonly List<string> _given = new();

    private readonly long? _offeredAt;

    /// <param name="things">What the host said is there.</param>
    /// <param name="offeredAt">The frame of the last snapshot held as it came: only a newer one says what's gone since.</param>
    public PlaceMenu(IReadOnlyList<PlaceThing> things, long? offeredAt = null) => (Things, _offeredAt) = (things, offeredAt);

    /// <summary>What the host said is there.</summary>
    public IReadOnlyList<PlaceThing> Things { get; }

    /// <summary>The row lit.</summary>
    public int Selected { get; private set; }

    /// <summary>The wrecks among them.</summary>
    public IReadOnlyList<string> Wrecks => Things.Where(t => t.Kind == PlaceKind.Wreck).Select(t => t.Wreck).ToList();

    /// <summary>What's still there: not a wreck revived since (by anyone; an away player's leaves the snapshots then), nor a battle that's over.</summary>
    public IReadOnlyList<PlaceThing> StillThere(WorldSnapshot? snapshot)
    {
        var now = snapshot is not null && (_offeredAt is not long at || snapshot.Frame > at) ? snapshot : null;
        return Things.Where(t => t.Kind switch
        {
            PlaceKind.Wreck => !_given.Contains(t.Wreck) && (now is null || now.Ships.Any(s => s.Id == t.Wreck && s.Wrecked)),
            PlaceKind.Battle => now?.Markers is null || now.Markers.Any(m => m.Id == t.Number),
            _ => true,
        }).ToList();
    }

    /// <summary>The menu's rows as they stand, null (the last) for flying on. The row lit stays on what it was on as others go.</summary>
    public IReadOnlyList<PlaceThing?> Rows(WorldSnapshot? snapshot)
    {
        var rows = StillThere(snapshot).Select(t => (PlaceThing?)t).Append(null).ToList();
        if (_shown is not null && !_shown.SequenceEqual(rows))
        {
            int at = rows.IndexOf(_shown[Selected]);
            Selected = at >= 0 ? at : Math.Min(Selected, rows.Count - 1);
        }
        _shown = rows;
        return rows;
    }

    private List<PlaceThing?>? _shown;

    /// <summary>A wreck was given crew.</summary>
    public void Gave(string wreck) => _given.Add(wreck);

    /// <summary>The host refused the last given crew: it's a wreck still, unless a snapshot says otherwise.</summary>
    public void Refused()
    {
        if (_given.Count > 0)
            _given.RemoveAt(_given.Count - 1);
    }

    /// <summary>A key: whether it chose, and what (null to fly on).</summary>
    public bool Press(MenuKey key, WorldSnapshot? snapshot, out PlaceThing? chosen)
    {
        var rows = Rows(snapshot);
        chosen = null;
        switch (key)
        {
            case MenuKey.Up or MenuKey.Down:
                Selected = (Selected + (key == MenuKey.Up ? rows.Count - 1 : 1)) % rows.Count;
                return false;
            case MenuKey.Select:
                chosen = rows[Selected];
                return true;
            case MenuKey.Cancel:
                return true;
            default:
                return false;
        }
    }
}
