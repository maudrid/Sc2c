// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;

namespace Crateris.Core.World;

/// <summary>
/// A battle's marker where it's fought (stage 4a item 6): its place, for
/// the players flying there to see and fly into. Every battle's is in the
/// snapshot; a client shows those at its own place (the host's rule for
/// which may be flown into is <see cref="GameWorld.MarkersFor"/>), and the
/// race it's against (stage 4b item 9): the encounter race's ship, the
/// enemy fleet's first ship's id in data/ships.json
/// (<see cref="WorldBattle.EnemyShip"/>), which the marker shows.
/// </summary>
public sealed record BattleMarkerSnapshot(int Id, int? Star, int? InnerPlanet, int X, int Y, string EnemyShip);

/// <summary>
/// A ship's status panel as UQM's shows it: its kind (a ship description's
/// id), crew and energy, each with its most; its captain's name (an index
/// in its race's strings, <see cref="Starship.CaptainsNameIndex"/>); the
/// keys its captain's window shows (<see cref="Starship.CurStatusFlags"/>);
/// and its element's crew and life, or that it's gone (the panel stops as
/// the ship's explosion ends, status.c's). Since stage 4b item 9, what the
/// ship's own code does to its captain's window: the frame its special key
/// shows (<see cref="CaptainSpecial"/>: the Shofixti's Glory Device's
/// cover where its code keeps its own, any frame of its sheet, 0 too;
/// every other ship DrawCaptainsWindow's <see cref="DrawnSpecial"/>), and
/// of the marks ModifySilhouette made on it since it was drawn, those still
/// showing, in order (<see cref="Marks"/>: <see cref="SilhouetteMarks.Shown"/>,
/// the Orz's marines aboard, the VUX's limpets; on the wire the newest
/// 1,024 at most). Equal by value.
/// </summary>
public sealed record BattleShipStatus(string Ship, int Crew, int MaxCrew, int Energy, int MaxEnergy, int Captain = 0,
    StatusFlags Flags = StatusFlags.None, int ElementCrew = 0, int LifeSpan = 0, bool Gone = false,
    int CaptainSpecial = BattleShipStatus.DrawnSpecial, IReadOnlyList<SilhouetteMarkSnapshot>? Marks = null, int Arrival = 0)
{
    /// <summary>
    /// The captain's window's frame DrawCaptainsWindow gives the special
    /// key (its background, then turn +1, thrust +5, weapon +3, special +3),
    /// which a ship's code may step from (the Shofixti's Glory Device, from
    /// the same frame: ShofixtiShip.Load).
    /// </summary>
    public const int DrawnSpecial = 1 + 5 + 3 + 3;

    public bool Equals(BattleShipStatus? other) =>
        other is not null && (Ship, Crew, MaxCrew, Energy, MaxEnergy, Captain, Flags, ElementCrew, LifeSpan, Gone, CaptainSpecial, Arrival)
            == (other.Ship, other.Crew, other.MaxCrew, other.Energy, other.MaxEnergy, other.Captain, other.Flags, other.ElementCrew,
                other.LifeSpan, other.Gone, other.CaptainSpecial, other.Arrival)
        && (Marks ?? Array.Empty<SilhouetteMarkSnapshot>()).SequenceEqual(other.Marks ?? Array.Empty<SilhouetteMarkSnapshot>());

    public override int GetHashCode() => HashCode.Combine(Ship, Crew, Energy, Captain, Flags, Marks?.Count ?? 0);
}

/// <summary>
/// A mark ModifySilhouette made on a ship's captain's window
/// (<see cref="SilhouetteMark"/>), as the snapshot sends it: the frame
/// stamped (its sheet and index), its place in the ship's status panel,
/// whether it's the window drawn afresh within the frame's rectangle
/// (MODIFY_SWAP) instead, and its ordinal among the ship's marks
/// (<see cref="SilhouetteMarks.ShownOrdinals"/>: a client draws those newer
/// than the last it drew).
/// </summary>
public sealed record SilhouetteMarkSnapshot(string Sheet, ushort Frame, short X, short Y, bool Erase, int Ordinal = 0);

/// <summary>
/// One player's ship in a battle, still in it (fighting, or destroyed in a
/// battle still running: its player watches); a ship that left (retreated,
/// disconnected) isn't listed. Its status and its place (world units, as
/// the elements'; a destroyed ship's last, where it exploded); whether
/// the battle's camera followed it this frame (<see cref="BattleSnapshot.Camera"/>
/// is then its player's own, UQM's exactly). The host with fleet ships in
/// the battle (stage 4b items 8 and 9): their ships to pick from and the
/// pick screen (<see cref="Armada"/>); null for a player who came in with
/// their own ship alone.
/// </summary>
public sealed record BattleFighterSnapshot(string PlayerId, BattleShipStatus Status, short X, short Y, bool Followed = false,
    BattleArmadaSnapshot? Armada = null);

/// <summary>
/// The host's fleet ships in a battle and the pick screen (stage 4b item 9;
/// <see cref="BattleFighter.FleetShips"/>, <see cref="BattleFighter.Pick"/>):
/// each fleet ship as it stands in the battle, in the fleet's order, and
/// the pick screen's cursor while the host chooses (null otherwise). The
/// flagship, always pickable while the host chooses, isn't listed: it's
/// the host's own ship. Equal by value.
/// </summary>
public sealed record BattleArmadaSnapshot(IReadOnlyList<BattleFleetShipSnapshot> Ships, BattlePickSnapshot? Pick)
{
    public bool Equals(BattleArmadaSnapshot? other) =>
        other is not null && Pick == other.Pick && Ships.SequenceEqual(other.Ships);

    public override int GetHashCode() => HashCode.Combine(Ships.Count, Pick);

    /// <summary>The fleet ship in a hangar slot, or null.</summary>
    public BattleFleetShipSnapshot? InSlot(int slot) => Ships.FirstOrDefault(s => s.Slot == slot);
}

/// <summary>
/// One of the host's fleet ships in a battle (<see cref="BattleFleetShip"/>),
/// as the pick screen shows it (DrawArmadaPickShip, DoPickBattleShip): its
/// hangar slot, its ship's id in data/ships.json, its captain's name (an
/// index in its race's strings), its crew now (as it joined, while it
/// waits; as it came out, once out) and most; how it came out
/// (<see cref="BattleFleetShip.Exit"/>: null while it waits or flies),
/// whether it has flown (<see cref="BattleFleetShip.Flown"/>), and whether
/// the host can pick it now (<see cref="Combat.Armada.CanPick"/>, and still
/// in the host's fleet).
/// </summary>
public sealed record BattleFleetShipSnapshot(int Slot, string Ship, int Captain, int Crew, int MaxCrew, BattleExit? Exit,
    bool Flown, bool CanPick);

/// <summary>
/// The pick screen's cursor (<see cref="Systems.PickShipMenu"/>'s
/// <see cref="Systems.PickShipMenu.Row"/> and <see cref="Systems.PickShipMenu.Column"/>).
/// </summary>
public sealed record BattlePickSnapshot(int Row, int Column)
{
    /// <summary>Whether the cursor is on the flagship.</summary>
    public bool OnFlagship => Column == Systems.PickShipMenu.FlagshipColumn;

    /// <summary>The hangar slot under the cursor, or null on the flagship (<see cref="Systems.PickShipMenu.Slot"/>).</summary>
    public int? Slot => Systems.PickShipMenu.SlotAt(Row, Column);
}

/// <summary>
/// One of a battle's elements as it's drawn this frame (the element's
/// current state, after the frame): what it is (<see cref="PrimType"/>),
/// where (world units, which wrap at the arena's size; a line's start as
/// drawn, its end in <see cref="X2"/>, <see cref="Y2"/>), a stamp's
/// sheet (the big size's, the client picking its zoom's size) and frame,
/// and a point's, line's or filled stamp's colour. A cloaked or undrawn
/// element (no prim) isn't sent. Since stage 6c item 4 its number in the
/// battle (<see cref="Element.Serial"/>: the same while it lives, never
/// another's in the battle; 0 for none), which a sound placed at it names
/// (<see cref="BattleSoundSnapshot.Element"/>), for a client's sound to
/// follow it as it moves.
/// </summary>
public sealed record BattleElementSnapshot(PrimType Prim, short X, short Y, short X2, short Y2, string Sheet, ushort Frame, int Color,
    int Id = 0);

/// <summary>
/// A sound a battle played (<see cref="BattleSound"/>), as the snapshot
/// sends it (stage 6c item 4): the sound (its bank and index), the number
/// of the element UQM places it at (<see cref="Combat.Element.Serial"/>; 0
/// for none: it plays from the centre), and that element's place as the
/// sound played (<see cref="BattleSound.X"/>: its display primitive's
/// point, a line's start; world units, in the coordinates of the frame
/// whose view it's placed by, <see cref="BattleSoundFrame"/>; 0 for none).
/// </summary>
public readonly record struct BattleSoundSnapshot(SoundRef Sound, int Element, short X, short Y)
{
    /// <summary>Whether it's placed at an element (else it plays from the centre).</summary>
    public bool Placed => Element != 0;

    public static BattleSoundSnapshot Of(BattleSound s) =>
        s.Placed ? new(s.Sound, s.ElementId, s.X, s.Y) : new(s.Sound, 0, 0, 0);
}

/// <summary>
/// What one of a battle's frames played (stage 6c item 4), for a client to
/// hear: the frame's number (<see cref="Battle.Frames"/>, as the frame's
/// <see cref="BattleCamera.Frame"/>), its sounds in the order they played
/// (<see cref="Battle.Sounds"/>), how many of them came first, played at
/// once (<see cref="Battle.SoundsPlayedAtOnce"/>: placed by the client's
/// view of the frame before, the rest by its view of this frame), its
/// stops (<see cref="Battle.SoundStops"/>: each the number of the sounds
/// played before it, every battle sound then playing stopped), and the
/// victory ditties it started (<see cref="Battle.Ditties"/>, everyone's in
/// the battle). Equal by value.
/// </summary>
public sealed record BattleSoundFrame(int Frame, IReadOnlyList<BattleSoundSnapshot> Sounds, int AtOnce, IReadOnlyList<int> Stops,
    IReadOnlyList<string> Ditties)
{
    /// <summary>
    /// How many world frames a battle frame's sounds are sent for (the
    /// snapshot goes unreliably, so each is repeated in the snapshots
    /// after its own; a client hears each frame's once, by its number).
    /// </summary>
    public const int RepeatFrames = 4;

    /// <summary>Whether the frame played, stopped or started nothing.</summary>
    public bool Empty => Sounds.Count == 0 && Stops.Count == 0 && Ditties.Count == 0;

    /// <summary>A battle's last frame's sounds, stops and ditties; null when it had none.</summary>
    public static BattleSoundFrame? Of(Battle battle)
    {
        if (battle.Sounds.Count == 0 && battle.SoundStops.Count == 0 && battle.Ditties.Count == 0)
            return null;
        return new BattleSoundFrame(battle.Frames, battle.Sounds.Select(BattleSoundSnapshot.Of).ToArray(), battle.SoundsPlayedAtOnce,
            battle.SoundStops.ToArray(), battle.Ditties.ToArray());
    }

    /// <summary>
    /// The frame as a player is sent it (the view filter): its sounds placed
    /// at an element out of <paramref name="inView"/> left out (those from
    /// the centre all kept), its at-once count and its stops counting the
    /// sounds kept; null when nothing is left. Itself when nothing is left out.
    /// </summary>
    public BattleSoundFrame? Seen(Func<BattleSoundSnapshot, bool> inView)
    {
        int kept = 0;
        foreach (var s in Sounds)
            if (!s.Placed || inView(s))
                ++kept;
        if (kept == Sounds.Count)
            return this;
        var sounds = new List<BattleSoundSnapshot>(kept);
        var keptBefore = new int[Sounds.Count + 1];   // of the first i sounds, how many are kept
        for (int i = 0; i < Sounds.Count; ++i)
        {
            bool keep = !Sounds[i].Placed || inView(Sounds[i]);
            if (keep)
                sounds.Add(Sounds[i]);
            keptBefore[i + 1] = keptBefore[i] + (keep ? 1 : 0);
        }
        // A stop with no sound kept since the one before it stops nothing more: kept once, as the battle keeps them.
        var stops = new List<int>(Stops.Count);
        foreach (int stop in Stops)
        {
            int at = keptBefore[Math.Clamp(stop, 0, Sounds.Count)];
            if (stops.Count == 0 || stops[^1] != at)
                stops.Add(at);
        }
        var seen = new BattleSoundFrame(Frame, sounds, keptBefore[Math.Clamp(AtOnce, 0, Sounds.Count)], stops, Ditties);
        return seen.Empty ? null : seen;
    }

    public bool Equals(BattleSoundFrame? other) =>
        other is not null && Frame == other.Frame && AtOnce == other.AtOnce && Sounds.SequenceEqual(other.Sounds)
        && Stops.SequenceEqual(other.Stops) && Ditties.SequenceEqual(other.Ditties);

    public override int GetHashCode() => HashCode.Combine(Frame, Sounds.Count, AtOnce, Stops.Count, Ditties.Count);
}

/// <summary>
/// A battle as the snapshot holds it (stage 4a item 11): its arena's size,
/// the enemy's ship and status and place, each player's ship in it, and its
/// elements. The host's world gives every element; a guest is sent its
/// own battle only, with only the elements near its ship (within UQM's
/// widest view of it, so any camera framing it and the enemy has what it
/// draws), and every ship's place and crew for the minimap. To draw it
/// (stage 4a item 12): the battle's camera this frame (<see cref="Camera"/>,
/// the one following <see cref="BattleFighterSnapshot.Followed"/>), and the
/// seed its stars come from (<see cref="Battle.Galaxy(uint)"/>). Since
/// stage 6c item 4 what its last few frames played (<see cref="Sounds"/>:
/// those of the last <see cref="BattleSoundFrame.RepeatFrames"/> world
/// frames that played, stopped or started anything, oldest first; a guest
/// is sent every one alone in the battle, those in its view with several
/// players in it, <see cref="SoundsSeenBy"/>).
/// </summary>
public sealed record BattleSnapshot(int Id, int Width, int Height, BattleShipStatus Enemy, short EnemyX, short EnemyY,
    IReadOnlyList<BattleFighterSnapshot> Fighters, IReadOnlyList<BattleElementSnapshot> Elements,
    BattleCamera Camera = default, uint StarSeed = 0, IReadOnlyList<BattleSoundFrame>? Sounds = null)
{
    /// <summary>The sounds' frames (<see cref="Sounds"/>), none for null.</summary>
    public IReadOnlyList<BattleSoundFrame> SoundFrames => Sounds ?? Array.Empty<BattleSoundFrame>();

    /// <summary>The player's own ship in it, or null.</summary>
    public BattleFighterSnapshot? FighterOf(string id) => Fighters.FirstOrDefault(f => f.PlayerId == id);

    /// <summary>
    /// Whether it's the last battle (<see cref="Battle.LastBattle"/>,
    /// endgame item 4): its enemy is the Sa-Matra, which is fought nowhere
    /// else and alone there (the battle refuses it otherwise), so a client
    /// tells it from the enemy's ship without anything more on the wire.
    /// Each player's own camera never zooms fully in there, as the battle's
    /// doesn't (<see cref="Battle.CalcReduction"/>), and the Sa-Matra's
    /// status slot is its captain's window alone.
    /// </summary>
    public bool LastBattle => Enemy.Ship == SaMatraShip.Id;

    /// <summary>UQM's widest view each way, in world units (its four-times zoom of the space window): how far round a ship its player is sent the elements.</summary>
    public const int ViewWidth = (Uqm.Units.SpaceWidth << Uqm.Units.OneShift) << 2, ViewHeight = (Uqm.Units.SpaceHeight << Uqm.Units.OneShift) << 2;

    /// <summary>A delta across the arena's seam, the shorter way round.</summary>
    public static int Wrap(int d, int size)
    {
        d %= size;
        if (d > size / 2)
            d -= size;
        else if (d < -size / 2)
            d += size;
        return d;
    }

    /// <summary>
    /// The battle as one player is sent it: every ship, and the elements
    /// within <see cref="ViewWidth"/> and <see cref="ViewHeight"/> of their
    /// own (of the enemy's for a player not in it); and the sounds
    /// (<see cref="SoundsSeenBy"/>).
    /// </summary>
    public BattleSnapshot SeenBy(string id)
    {
        var me = FighterOf(id);
        short cx = me?.X ?? EnemyX, cy = me?.Y ?? EnemyY;
        return this with
        {
            Elements = Elements.Where(e => Near(e.X, e.Y, cx, cy)).ToList(),
            Sounds = Sounds is null ? null : SoundsSeenBy(id),
        };
    }

    /// <summary>
    /// The sounds' frames as <paramref name="id"/> is sent them and hears
    /// them (stage 6c item 4). With one player in the battle (one in
    /// <see cref="Fighters"/>, the players in it this frame, flying or
    /// watching), every sound, as UQM plays every one wherever it is in
    /// the arena. With several, the view filter (co-op rule 15,
    /// <c>differences.md</c> row 124): a sound placed at an element if its
    /// place is within <see cref="ViewWidth"/> and <see cref="ViewHeight"/>
    /// of their ship (of the enemy's for a player not in it), one from the
    /// centre always, as are the stops and ditties
    /// (<see cref="BattleSoundFrame.Seen"/>). The rule is this snapshot's:
    /// as a second player comes in, the frames still repeated are filtered
    /// from then on, and as the others leave, every sound is sent again.
    /// </summary>
    public IReadOnlyList<BattleSoundFrame> SoundsSeenBy(string id)
    {
        if (Fighters.Count <= 1)
            return SoundFrames;
        var me = FighterOf(id);
        return SoundsSeenFrom(me?.X ?? EnemyX, me?.Y ?? EnemyY);
    }

    private IReadOnlyList<BattleSoundFrame> SoundsSeenFrom(short cx, short cy)
    {
        var frames = SoundFrames;
        if (frames.Count == 0)
            return frames;
        var seen = new List<BattleSoundFrame>(frames.Count);
        foreach (var f in frames)
            if (f.Seen(s => Near(s.X, s.Y, cx, cy)) is { } kept)
                seen.Add(kept);
        return seen;
    }

    private bool Near(short x, short y, short cx, short cy) =>
        Math.Abs(Wrap(x - cx, Width)) <= ViewWidth && Math.Abs(Wrap(y - cy, Height)) <= ViewHeight;

    public bool Equals(BattleSnapshot? other) =>
        other is not null && (Id, Width, Height, Enemy, EnemyX, EnemyY, Camera, StarSeed)
        == (other.Id, other.Width, other.Height, other.Enemy, other.EnemyX, other.EnemyY, other.Camera, other.StarSeed)
        && Fighters.SequenceEqual(other.Fighters) && Elements.SequenceEqual(other.Elements)
        && SoundFrames.SequenceEqual(other.SoundFrames);

    public override int GetHashCode() => HashCode.Combine(Id, Fighters.Count, Elements.Count);
}
