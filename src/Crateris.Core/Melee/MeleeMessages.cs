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

/// <summary>Something said to everyone in a melee (someone joined, or left): its number in the melee, from 1, and its words.</summary>
public sealed record MeleeNotice(int Number, string Text);

/// <summary>
/// A hosted melee as a guest is told of it, whole, whenever anything in it
/// has changed (reliable, in order): everything but the battle's frames
/// (<see cref="MeleeFrame"/>).
/// </summary>
/// <param name="You">The guest's own number.</param>
/// <param name="Phase">Where the host is.</param>
/// <param name="Battle">The battle's number in the melee; on the setup screen the next one's.</param>
/// <param name="Outcome">How the last battle ended.</param>
/// <param name="Revision">Counts the setup's changes and the sides': a confirmation says which one it's of.</param>
/// <param name="ChangedBy">Who made the last one.</param>
/// <param name="Handled">How many of this guest's requests the host has dealt with: those after them are still on their way.</param>
/// <param name="Table">The players and their sides.</param>
/// <param name="Top">The setup's top team.</param>
/// <param name="Bottom">Its bottom one.</param>
/// <param name="Fighting">The battle's own teams, by the sides' numbers, from the fade to it until it's over: the setup can change meanwhile, for the next.</param>
/// <param name="Notices">The last things said, oldest first.</param>
public sealed record MeleeState(int You, MeleePhase Phase, int Battle, MeleePickOutcome Outcome, int Revision, int ChangedBy, int Handled,
    MeleeTable Table, MeleeTeam Top, MeleeTeam Bottom, IReadOnlyList<MeleeTeam>? Fighting, IReadOnlyList<MeleeNotice> Notices)
{
    /// <summary>The setup as the guest's own screen has it.</summary>
    public MeleeSetup Setup => new(new MeleeSide(Table.Top.SeenBy(You), Top), new MeleeSide(Table.Bottom.SeenBy(You), Bottom));
}

/// <summary>A side of a battle in a frame's message.</summary>
/// <param name="Player">Whose turn it is on it, or null: the computer's.</param>
/// <param name="Picks">How many ships it has been asked for: which pick this is.</param>
/// <param name="Picking">Whether it must pick now, the battle standing still.</param>
/// <param name="Cursor">Its cursor on the pick screen, if it's up on the host.</param>
/// <param name="Crossed">Its dead ships, a bit for each slot.</param>
public sealed record MeleeFrameSide(int? Player, int Picks, bool Picking, (int Row, int Column)? Cursor, int Crossed);

/// <summary>
/// The battle as a guest is sent it 24 times a second, unreliably: each
/// message stands alone, so one lost or late is made good by the next.
/// </summary>
/// <param name="Number">Counts the host's messages: one not after the last taken is late, and dropped.</param>
/// <param name="Battle">The battle's number.</param>
/// <param name="Frames">How many frames it has gone.</param>
/// <param name="Paused">Whether the host has it paused.</param>
/// <param name="Over">Whether its game over is up.</param>
/// <param name="Bottom">Side 0.</param>
/// <param name="Top">Side 1.</param>
/// <param name="Shown">The battle (<see cref="MeleeBattleView"/>) with its last few frames' sounds; null before its first frame, or if the guest has said it has this one.</param>
public sealed record MeleeFrame(int Number, int Battle, int Frames, bool Paused, bool Over, MeleeFrameSide Bottom, MeleeFrameSide Top,
    BattleSnapshot? Shown)
{
    public MeleeFrameSide this[int side] => side == MeleeBattle.Top ? Top : Bottom;
}

/// <summary>One side's keys in a guest's message, and their cursor while they pick (null when they don't).</summary>
public sealed record MeleeSideKeys(BattleInput Keys, (int Row, int Column)? Cursor);

/// <summary>
/// What a guest sends every frame, unreliably, wherever the melee is: the
/// host takes a guest it doesn't hear from as gone. Both sides' are in it,
/// for a guest who has them both (two players at their keyboard: 6d item 9); the host reads those whose turn
/// is this guest's.
/// </summary>
/// <param name="Number">Counts the guest's messages: one not after the last taken is dropped.</param>
/// <param name="Battle">The battle the rest is of: 0 for none.</param>
/// <param name="Has">The last of its frames the guest has.</param>
/// <param name="Bottom">Side 0's keys, for the frames from <paramref name="Has"/> and the input delay on.</param>
/// <param name="Top">Side 1's.</param>
public sealed record MeleeKeys(int Number, int Battle, int Has, MeleeSideKeys Bottom, MeleeSideKeys Top)
{
    public MeleeSideKeys this[int side] => side == MeleeBattle.Top ? Top : Bottom;
}

/// <summary>What a guest asks of the host (reliable, in order), which checks each: one that can't be done is passed over.</summary>
public abstract record MeleeRequest
{
    /// <summary>A change to a team of a side the guest is on: a ship, the name, or the whole team (a control is the host's to change).</summary>
    public sealed record Edit(MeleeEdit Change) : MeleeRequest;

    /// <summary>To play a side, after those who have it; the other one too if it's the guest's already: two players at their keyboard.</summary>
    /// <param name="Second">The second one's name, or null (<see cref="MeleePlayer.Second"/>).</param>
    public sealed record Sit(MeleePlace Side, string? Second = null) : MeleeRequest;

    /// <summary>To leave a side: to watch, or play the other one alone.</summary>
    public sealed record Stand(MeleePlace Side) : MeleeRequest;

    /// <summary>Battle!, with the setup as of a revision (<see cref="MeleeState.Revision"/>).</summary>
    public sealed record Confirm(int Revision) : MeleeRequest;

    /// <summary>The confirmation taken back.</summary>
    public sealed record Unconfirm : MeleeRequest;

    /// <summary>A ship for a side, the guest's turn: the one in a slot, or null for "?".</summary>
    public sealed record Pick(int Battle, int Side, int Number, int? Slot) : MeleeRequest;

    /// <summary>A battle given up, by "Really Quit?"'s Yes.</summary>
    public sealed record GiveUp(int Battle) : MeleeRequest;

    /// <summary>A battle's game over seen: a key pressed on it.</summary>
    public sealed record Seen(int Battle) : MeleeRequest;
}
