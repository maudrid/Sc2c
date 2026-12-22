// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/sounds.c: ProcessSound,
// FlushSounds, PlaySound's event, RemoveSoundsForObject; src/uqm/sounds.h:
// SOUND_EFFECTS; src/uqm/tactrans.c: PlayDitty), Copyright Paul Reiche,
// Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.Combat;

/// <summary>
/// A sound as UQM names one (a SOUND): its bank, a SNDRES resource
/// (<c>sounds.battle</c>, the battle's own; a ship's <c>ship_sounds</c>,
/// <c>ship.spathi.sounds</c> and the like), and its index there
/// (SetAbsSoundIndex; a ship's weapon is its bank's first), as the code
/// asks for it. UQM takes the index round the bank's count as it plays it
/// (SetAbsStringTableIndex): the Melnorme's code asks for its third and
/// fourth sounds (the shot's level going up, the shot let go), and its
/// bank has two, so those play its first and second. The index is kept
/// as asked, the battle not knowing the content's banks; whoever plays it
/// takes it round the bank's count as UQM does.
/// </summary>
public readonly record struct SoundRef(string Bank, int Index)
{
    /// <summary>GAME_SOUNDS: the battle's own bank (<see cref="BattleSoundEffect"/>).</summary>
    public const string BattleBank = "sounds.battle";

    public override string ToString() => $"{Bank} {Index}";
}

/// <summary>SOUND_EFFECTS (sounds.h): the sounds of the battle's own bank, <see cref="SoundRef.BattleBank"/>.</summary>
public enum BattleSoundEffect
{
    /// <summary>A ship picks up floating crew (crew_collision).</summary>
    GrabCrew = 0,
    /// <summary>A ship blows up (StartShipExplosion).</summary>
    ShipExplodes,
    TargetDamagedFor1Pt,
    TargetDamagedFor23Pt,
    TargetDamagedFor45Pt,
    TargetDamagedFor6PlusPt,
}

/// <summary>
/// A sound the battle played (PlaySound: from the frame's queue as it's
/// flushed, or at once), with the element UQM places it at, if any, and
/// the place it's put at, CalcSoundPosition's: the point of the element's
/// display primitive as the frame's (or for a sound played at once, the
/// last frame's) PostProcessQueue set it (<see cref="Element.PrimPointX"/>:
/// a line's start, before its PostProcess, so a laser's sound is at the
/// gun, not at its tip; anything else's place after its PostProcess). X
/// and Y are that point in world units, as the elements' places are (what
/// a player's own view places it by); PanX and PanY are UQM's own, display
/// pixels from the centre of the host's view at its zoom. For a queued
/// sound the element is the <c>ProcessSound</c> call's (not always the one
/// that made the sound: damage is placed at what was hit, a crew pick-up at
/// the ship that grabs it), or none when that element was removed before
/// the flush (UQM lets go of it, <c>RemoveSoundsForObject</c>); for a sound
/// played at once (a ship's explosion, the Glory Device) the call's. UQM's
/// sound then follows its element as it moves, until it's removed
/// (<c>UpdateSoundPositions</c>): the player's sound does that by the
/// element (stage 6c items 4 and 6). <see cref="Element"/> is the element
/// as it was then: the list reuses its elements, so it is the one meant
/// only until the next frame; <see cref="ElementId"/> is its number in the
/// battle as it played (<see cref="Combat.Element.Serial"/>, 0 for none),
/// which the snapshot sends (stage 6c item 4).
/// </summary>
public readonly record struct BattleSound(SoundRef Sound, Element? Element, short X, short Y, short PanX, short PanY,
    int ElementId = 0)
{
    /// <summary>Whether it's placed at an element (UQM's positional sound; else it plays from the centre).</summary>
    public bool Placed => Element != null;

    public override string ToString() => Element is { } e ? $"{Sound} at element {e.Slot} ({X}, {Y})" : $"{Sound}";
}

// sounds.c's battle queue, and the sounds and ditties each frame plays.
public sealed partial class Battle
{
    /// <summary>MAX_SOUNDS: the most sounds queued (ProcessSound) a frame; the rest are dropped.</summary>
    public const int MaxSounds = 8;

    // sound_buf and sound_posobj: the queue, a null sound taking its place
    // but playing nothing (a ship without sounds; the closed queue's).
    private readonly SoundRef?[] _soundQueue = new SoundRef?[MaxSounds];
    private readonly Element?[] _soundQueueAt = new Element?[MaxSounds];
    private int _numSounds;

    private readonly List<BattleSound> _sounds = new();
    private readonly List<string> _ditties = new();
    private readonly List<int> _soundStops = new();

    /// <summary>
    /// The sounds the last frame (<see cref="Step(Func{Starship, BattleInput})"/>)
    /// played, in the order UQM plays them: those played at once as they
    /// were, then the frame's queue as RedrawQueue flushed it.
    /// </summary>
    public IReadOnlyList<BattleSound> Sounds => _sounds;

    /// <summary>
    /// How many of <see cref="Sounds"/> came first, played at once (a ship's
    /// explosion, the Glory Device: in the frame's processing, before its
    /// PostProcessQueue), the rest being the queue flushed after it. A sound
    /// played at once is placed by its element's display primitive as the
    /// last frame left it, so at the last frame's view; a flushed one at
    /// this frame's (<see cref="BattleSound"/>).
    /// </summary>
    public int SoundsPlayedAtOnce { get; private set; }

    /// <summary>
    /// The victory ditties the last frame started (PlayDitty), by their
    /// MUSICRES resource (<c>ship.spathi.ditty</c>): a ship's, as a ship
    /// it fought finished dying (cleanup_dead_ship). The battle's, heard by
    /// everyone in it (stage 6c item 3: an enemy's too); the next
    /// ship's pick waits only UQM's 72 frames (MIN_DITTY_FRAME_COUNT),
    /// never for the ditty's end (question 29), so the battle's frames are
    /// the same whatever plays.
    /// </summary>
    public IReadOnlyList<string> Ditties => _ditties;

    /// <summary>
    /// Each StopSound the last frame called (new_ship's, as a dead ship's
    /// side picks its next ship; and the battle's end's, after the frame's
    /// sounds, as UQM's Battle and UninitShips stop them after the last
    /// frame, <see cref="InBattle"/>; and the world's at a co-op game over,
    /// which stops the battle with others still in it): every sound then
    /// playing stops, those of the battle (UQM's five channels; the
    /// player's, stage 6c item 6), the ditty and the music aside. Each is
    /// the number of <see cref="Sounds"/> played in the frame before it:
    /// those after it (the frame's queue, flushed at its end) play on. A
    /// stop with nothing played since the one before it stops nothing more,
    /// and is kept once. In co-op the pick can come while others fight, and
    /// their sounds then playing stop as UQM's would (<c>differences.md</c>
    /// row 123). A battle that ends between frames (the last ship of a side
    /// leaving, <see cref="Leave"/>, <see cref="LeaveArmada"/>) adds its stop
    /// to the last frame's list, which may have been read already: whoever
    /// plays the battle's sounds treats the battle's end itself, however it
    /// comes (and the game's), as stopping them for every player in it.
    /// </summary>
    public IReadOnlyList<int> SoundStops => _soundStops;

    // A frame's sounds start afresh (Step).
    private void ClearFrameSounds()
    {
        _sounds.Clear();
        _ditties.Clear();
        _soundStops.Clear();
        SoundsPlayedAtOnce = 0;
    }

    // StopSound: every sound playing stopped (once, if nothing played since the last). Also the
    // world's, as a co-op game over stops the battle with others still in it (UQM's flagship's
    // death ends its battle, stopping every sound: differences.md row 123).
    internal void StopSound()
    {
        if (_soundStops.Count == 0 || _soundStops[^1] != _sounds.Count)
            _soundStops.Add(_sounds.Count);
    }

    /// <summary>A sound of a ship's bank (its RACE_DESC's ship_sounds), or none for a ship without one.</summary>
    internal static SoundRef? ShipSound(RaceDesc rd, int index) =>
        rd.Sounds is { } bank ? new SoundRef(bank, index) : null;

    /// <summary>A ship's sound, by its element's ship.</summary>
    internal static SoundRef? ShipSound(Element ship, int index) => ShipSound(ship.Parent!.RaceDesc!, index);

    /// <summary>A sound of the battle's own bank (SetAbsSoundIndex (GameSounds, ...)).</summary>
    internal static SoundRef GameSound(BattleSoundEffect effect) => new(SoundRef.BattleBank, (int)effect);

    /// <summary>
    /// The damage sound for <paramref name="damage"/> points (weapon_collision,
    /// collision): TARGET_DAMAGED_FOR_1_PT + damage / 2, at most the 6-plus one.
    /// </summary>
    internal static SoundRef DamageSound(int damage) => GameSound((BattleSoundEffect)Math.Min(
        (int)BattleSoundEffect.TargetDamagedFor1Pt + (damage >> 1), (int)BattleSoundEffect.TargetDamagedFor6PlusPt));

    /// <summary>
    /// ProcessSound: a sound queued for the frame's end (FlushSounds), placed
    /// at <paramref name="at"/>, if there's room: at most
    /// <see cref="MaxSounds"/> a frame, the rest dropped.
    /// </summary>
    internal void ProcessSound(SoundRef? sound, Element? at)
    {
        if (_numSounds < MaxSounds)
        {
            _soundQueue[_numSounds] = sound;
            _soundQueueAt[_numSounds++] = at;
        }
    }

    /// <summary>
    /// ProcessSound ((SOUND)~0), as a dead ship waits for its next
    /// (preprocess_dead_ship, cleanup_dead_ship): the frame's queue emptied
    /// and filled with nothing, so no sound queued this frame plays. UQM's
    /// battles have one ship a side, so only the winner flies then; with
    /// more (co-op), only while fewer than two ships fly (stage 6c's
    /// question 35, <c>differences.md</c>): two fighting on keep their
    /// sounds. <paramref name="deadShip"/> is the dead ship's element.
    /// </summary>
    private void CloseSoundQueue(Element deadShip)
    {
        if (ShipsFlying(deadShip) >= 2)
            return;
        Array.Clear(_soundQueue);
        Array.Clear(_soundQueueAt);
        _numSounds = MaxSounds;
    }

    // The ships flying but deadShip's: in the battle with crew, not dead and
    // waiting for their next (a ship that warped out keeps its crew).
    private int ShipsFlying(Element deadShip)
    {
        int flying = 0;
        for (var e = List.Head; e != null; e = e.Succ)
            if ((e.StateFlags & ElementFlags.PlayerShip) != 0 && e != deadShip
                && e.Parent?.RaceDesc is { CrewLevel: > 0 } && e.DeathFunc != (ElementProcess)NewShip)
                ++flying;
        return flying;
    }

    // FlushSounds, at RedrawQueue's end: the queue played in order, each at
    // its element as it is now.
    private void FlushSounds()
    {
        for (int i = 0; i < _numSounds; ++i)
            PlaySound(_soundQueue[i], _soundQueueAt[i]);
        Array.Clear(_soundQueue);
        Array.Clear(_soundQueueAt);
        _numSounds = 0;
    }

    /// <summary>
    /// PlaySound: a sound played now (none for a null one), placed at
    /// <paramref name="at"/>'s display primitive's point as it is now
    /// (CalcSoundPosition), or from the centre without one.
    /// </summary>
    internal void PlaySound(SoundRef? sound, Element? at)
    {
        if (sound is not { } s)
            return;
        _sounds.Add(at == null ? new BattleSound(s, null, 0, 0, 0, 0)
            : new BattleSound(s, at, at.PrimPointX, at.PrimPointY, at.PanX, at.PanY, at.Serial));
    }

    // RemoveSoundsForObject, as RemoveElement calls it with positional sound
    // on: a queued sound placed at a removed element plays from the centre.
    private void RemoveSoundsFor(Element e)
    {
        for (int i = 0; i < _numSounds; ++i)
            if (_soundQueueAt[i] == e)
                _soundQueueAt[i] = null;
    }

    // PlayDitty: the winner's victory ditty (none for a ship without one: the Sa-Matra's).
    private void PlayDitty(Starship ship)
    {
        if (ship.RaceDesc?.VictoryDitty is { } ditty)
            _ditties.Add(ditty);
    }
}
