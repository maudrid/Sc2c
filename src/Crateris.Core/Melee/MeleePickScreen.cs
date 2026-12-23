// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/pickmele.c
// GetInitialMeleeStarShips, GetNextMeleeStarShip, GetMeleeStarShips,
// DoGetMelee, SelectShip_processInput, selectShipHuman,
// selectShipComputer, updateMeleeSelection, MeleeGameOver; src/uqm/confirm.c
// DoConfirmExit; src/uqm/gameinp.c UpdateInputState, ConfirmExit;
// src/uqm/battle.c Battle), Copyright Paul Reiche, Fred Ford and Toys for
// Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Session;
using Crateris.Core.Systems;

namespace Crateris.Core.Melee;

/// <summary>Who picks for a side, as the pick screen sees it (UQM's selectShipHuman, selectShipNetwork, selectShipComputer).</summary>
public enum MeleePicker
{
    /// <summary>Someone at this computer, with the side's own battle keys.</summary>
    Here,
    /// <summary>Someone at another: the pick is heard of, and where their cursor is (<see cref="MeleePickScreen.MoveCursor"/>).</summary>
    Elsewhere,
    /// <summary>This computer, half a second after the pick begins.</summary>
    Computer,
    /// <summary>The computer, but the host's: on a guest's copy, where its pick is heard of. Its cursor is <see cref="Computer"/>'s.</summary>
    ComputerElsewhere,
}

/// <summary>
/// The melee as its pick screen sees it: which sides must pick and who for
/// each, their fleets, and the picks. <see cref="MeleeBattle"/> is one; a
/// guest's copy of the host's another.
/// </summary>
public interface IMeleePicks
{
    /// <summary>The sides that must pick a ship before the battle goes on (<see cref="MeleeBattle.Picking"/>).</summary>
    IReadOnlyList<int> Picking { get; }

    /// <summary>Who picks for a side now. It can change while the side picks (a guest gone).</summary>
    MeleePicker Picker(int side);

    /// <summary>A side's team as it started.</summary>
    MeleeTeam Team(int side);

    /// <summary>What a side's fleet cost as the battle started.</summary>
    int StartingValue(int side);

    /// <summary>What its ships not crossed out cost together.</summary>
    int Value(int side);

    /// <summary>
    /// Whether the ship a side has in a slot is crossed out: it died. A side is asked for its next ship
    /// because one died, so how many are tells one of its picks from the next: a copy of the melee must
    /// have the new cross by the time it has the side in <see cref="Picking"/> again.
    /// </summary>
    bool CrossedOut(int side, int slot);

    /// <summary>A side's pick: the ship in a slot, or one of its ships left at random for null. False, the side still picking, for a slot without one.</summary>
    bool Pick(int side, int? slot);

    /// <summary>Whether the battle is over, a side without ships left.</summary>
    bool Over { get; }
}

/// <summary>What the pick screen is doing.</summary>
public enum MeleePickState
{
    /// <summary>The battle goes on: the screen only waits for a pick or the end, keeping the keys' state (and F10's "Really Quit?").</summary>
    Battle,
    /// <summary>The first picks' boxes are up and the screen fades in (<see cref="MeleePickScreen.FadeTime"/>).</summary>
    FadeIn,
    /// <summary>One or both sides pick.</summary>
    Pick,
    /// <summary>"Really Quit?", over what was there, which waits: <see cref="MeleePickScreen.Quit"/>.</summary>
    Confirm,
    /// <summary>The game over: both boxes, until a key.</summary>
    Over,
    /// <summary>Done: <see cref="MeleePickScreen.Outcome"/>.</summary>
    Ended,
}

/// <summary>How the melee ended.</summary>
public enum MeleePickOutcome
{
    /// <summary>It hasn't.</summary>
    None,
    /// <summary>Its game over was seen: back to the setup screen.</summary>
    Finished,
    /// <summary>Given up, in a pick or the battle: back to the setup screen, without a game over.</summary>
    GivenUp,
    /// <summary>F10's Yes at the game over: UQM leaves Super Melee for the main menu.</summary>
    Quit,
}

/// <summary>
/// What UQM's picks draw, asked for as a turn goes (<see cref="MeleePickScreen.Drawing"/>), where UQM's
/// code draws it; the side it's of comes with it, where it has one.
/// </summary>
public enum MeleePickDraw
{
    /// <summary>The whole screen cleared, black (InitShips).</summary>
    Screen,
    /// <summary>A side's box (DrawPickMeleeFrame).</summary>
    Box,
    /// <summary>A side's cursor begins to flash where it is (Flash_start).</summary>
    FlashStart,
    /// <summary>Its flash's turn: drawn anew if its brightness changes now (Flash_process).</summary>
    Flash,
    /// <summary>Its cursor has moved (Flash_setRect).</summary>
    FlashMoved,
    /// <summary>Its flash is over, what it flashed put back (Flash_terminate).</summary>
    FlashEnd,
    /// <summary>"Really Quit?" opens (DoConfirmExit).</summary>
    Confirm,
    /// <summary>Its other answer lit.</summary>
    ConfirmAnswer,
    /// <summary>What was under it.</summary>
    ConfirmLeft,
}

/// <summary>
/// Super Melee's pick screen and its game over, without their drawing
/// (pickmele.c): each side's cursor over its box's 7 columns and the eighth's
/// "?" (one at random) and Exit under it, moved by the side's own battle keys;
/// the computer's pick, a pick made elsewhere, and "Really Quit?". One lasts a
/// whole battle: it watches the melee (<see cref="IMeleePicks"/>) for the sides
/// that must pick and for its end.
///
/// Driven by keys (<see cref="Input"/>, told of all of them as they come, the
/// battle's too) and <see cref="Step"/>, a turn of UQM's loops, due at
/// <see cref="Due"/>: 120 a second in a pick, 30 in "Really Quit?", one a
/// frame in the battle, before the frame. The view draws what
/// <see cref="Drawing"/> asks for as a turn goes and plays <see cref="Sounds"/>.
/// While <see cref="State"/> is anything but <see cref="MeleePickState.Battle"/>
/// the battle stands still.
/// </summary>
public sealed class MeleePickScreen
{
    /// <summary>NUM_PICKMELEE_ROWS and NUM_PICKMELEE_COLUMNS: a box's slots. The cursor's column <see cref="Columns"/> is "?" (row 0) and Exit (row 1).</summary>
    public const int Rows = 2, Columns = 7;

    /// <summary>The first picks' fade in and what UQM waits after it (GetInitialMeleeStarShips), in ticks.</summary>
    public const int FadeTime = MenuInput.OneSecond / 2 + MenuInput.OneSecond / 60;

    /// <summary>How long the computer waits before it picks (COMPUTER_SELECTION_DELAY).</summary>
    public const int ComputerDelay = MenuInput.OneSecond / 2;

    /// <summary>How long the game over lasts with the computer on both sides, unless a key ends it before.</summary>
    public const int OverTime = 4 * MenuInput.OneSecond;

    /// <summary>What UQM waits after a turn of a pick, and of "Really Quit?", in ticks.</summary>
    public const int PickSleep = MenuInput.OneSecond / 120, ConfirmSleep = MenuInput.OneSecond / 30;

    private sealed class Cursor
    {
        public bool Selecting, Done;
        public int Row, Column;
        public long Since;             // timeIn
        public MeleePicker Picker;
        public int Lost;               // its ships crossed out as the pick began: which of its picks this is
        public (int Row, int Column, int Lost)? Moved;   // from elsewhere, not shown yet, and in which pick
    }

    private readonly IMeleePicks _melee;
    private readonly Cursor[] _sides = { new(), new() };
    private readonly List<MenuSound> _sounds = new();
    private readonly IEnumerator<bool> _run;
    private MeleePickState _state = MeleePickState.Battle;
    private bool _opened;          // the first picks' screen was cleared and faded in
    private bool _turn;            // a turn given and not taken yet (UpdateInputState)
    private bool _exitKey;         // F10 down (KEY_EXIT)
    private bool _exitRequested;   // ExitRequested: "Really Quit?" at the next turn
    private bool _abort;           // CHECK_ABORT
    private bool _left;            // GiveUp's, not F10's

    /// <param name="melee">The battle, as its picks see it.</param>
    /// <param name="now">The time, in ticks (<see cref="MenuInput.OneSecond"/> a second), as <see cref="Step"/>'s.</param>
    /// <param name="underway">The battle is on already, its first picks made or being made: the screen isn't cleared and faded in for the first pick seen here.</param>
    /// <param name="input">The keys, if they're another screen's too (the setup screen's, which the battle came from: UQM has one state of the keys for all), so that one held goes on being held; none: this screen's own.</param>
    public MeleePickScreen(IMeleePicks melee, long now, bool underway = false, MenuInput? input = null)
    {
        _melee = melee;
        Input = input ?? new MenuInput();
        _opened = underway;
        Now = now;
        Input.SetDefaultRepeat(now);
        Input.SetMenuSounds(underway ? MenuPair.None : MenuPair.Menu);   // the setup screen's still, until the first pick's first turn is over
        _run = Run().GetEnumerator();
    }

    /// <summary>The keys: tell it of each as it goes down or comes up, the menus' and both sides' battle keys (<see cref="MenuInput.BattleKeyDown"/>).</summary>
    public MenuInput Input { get; }

    /// <summary>
    /// Which of <see cref="Input"/>'s two sets of battle keys a side picks with; without it, each side its own (UQM's
    /// templates: the first player's is the bottom's, the second's the top's).
    /// </summary>
    public Func<int, int>? KeySet { get; init; }

    /// <summary>
    /// Whether the game over is over, asked each of its turns with whether a
    /// key has been pressed on it here (stage 6d item 8: UQM's netmelee waits
    /// for the other side too); none: once one has.
    /// </summary>
    public Func<bool, bool>? OverDone { get; init; }

    /// <summary>It follows a pick screen elsewhere (a guest's copy of the host's): its game over doesn't end by the time, but with that one.</summary>
    public bool Follows { get; init; }

    public MeleePickState State => Quit is not null ? MeleePickState.Confirm : _state;

    /// <summary>Set once <see cref="State"/> is <see cref="MeleePickState.Ended"/>.</summary>
    public MeleePickOutcome Outcome { get; private set; }

    /// <summary>"Really Quit?", while it's up.</summary>
    public QuitConfirm? Quit { get; private set; }

    /// <summary>
    /// Called for each of the things UQM draws in a <see cref="Step"/>, in its order, as the properties
    /// stand when UQM draws it; with the side it's of, -1 for none.
    /// </summary>
    public Action<MeleePickDraw, int>? Drawing { get; set; }

    /// <summary>The time as the turn goes (GetTimeCounter: UQM's own waits within a turn move it on), for what flashes.</summary>
    public long Now { get; private set; }

    /// <summary>When the next turn is due: the last one's time and its waits. In the battle and the game over, any time (UQM's game over doesn't wait between turns).</summary>
    public long Due => _state == MeleePickState.FadeIn ? _fadedIn : Now;

    private long _fadedIn;

    /// <summary>The last turn's menu sounds, in order (one channel: the last is heard).</summary>
    public IReadOnlyList<MenuSound> Sounds => _sounds;

    /// <summary>
    /// A side's cursor, or null if it isn't picking: its row and column (<see cref="Columns"/>
    /// for "?" and Exit), and whether its pick is made, while the other side's isn't.
    /// </summary>
    public (int Row, int Column, bool Done)? CursorOf(int side) =>
        _sides[side] is { Selecting: true } s ? (s.Row, s.Column, s.Done) : null;

    /// <summary>Who picks for a side, as its flash shows it: as the last turn found it.</summary>
    public MeleePicker PickerOf(int side) => _sides[side].Picker;

    public MeleeTeam Team(int side) => _melee.Team(side);
    public int StartingValue(int side) => _melee.StartingValue(side);
    public int Value(int side) => _melee.Value(side);
    public bool CrossedOut(int side, int slot) => _melee.CrossedOut(side, slot);

    /// <summary>F10 (KEY_EXIT), wherever the melee is: "Really Quit?", once the next turn is over, unless it's up.</summary>
    public void AskQuit() => _exitKey = true;

    /// <summary>
    /// The melee was ended from outside this screen (the host's end of it,
    /// say): given up at the next turn, or at the game over that seen.
    /// </summary>
    public void GiveUp() => _abort = _left = true;

    /// <summary>Another player's cursor, for a side picked for elsewhere: shown at the pick's next turn, without a sound (one that comes before the pick is up, or as it fades in, once it can be). Ignored for any other side, and for a place there isn't.</summary>
    public void MoveCursor(int side, int row, int column)
    {
        if (_melee.Picking.Contains(side) && _melee.Picker(side) == MeleePicker.Elsewhere
            && row is >= 0 and < Rows && column is >= 0 and <= Columns)
            _sides[side].Moved = (row, column, Lost(side));
    }

    private int Lost(int side) => Enumerable.Range(0, MeleeTeam.Slots).Count(slot => _melee.CrossedOut(side, slot));

    /// <summary>A turn at <paramref name="now"/>, not before <see cref="Due"/>: the keys' pulses, then what they do.</summary>
    public void Step(long now)
    {
        _sounds.Clear();
        if (_state == MeleePickState.Ended)
            return;
        Now = now;
        _turn = true;
        if (!_run.MoveNext())
            _state = MeleePickState.Ended;
    }

    // What follows is UQM's own code from one UpdateInputState to the next: each "yield" waits for the next turn.

    // The turn given, if it isn't taken: one that begins a pick or the game over is their first turn too.
    private bool TakeTurn()
    {
        bool given = _turn;
        _turn = false;
        return given;
    }

    // Battle, as far as this screen sees it.
    private IEnumerable<bool> Run()
    {
        while (true)
        {
            while (!_turn)
                yield return true;
            if (_melee.Over && !_abort)
            {
                foreach (var _ in GameOver())
                    yield return true;
                Outcome = _abort && !_left ? MeleePickOutcome.Quit : MeleePickOutcome.Finished;
                yield break;
            }
            if (_melee.Picking.Count > 0)
            {
                foreach (var _ in Pick())
                    yield return true;
            }
            else
            {
                foreach (var _ in UpdateInput())
                    yield return true;
                Input.SetMenuSounds(MenuPair.None);
            }
            if (_abort)
            {
                Outcome = MeleePickOutcome.GivenUp;
                yield break;
            }
        }
    }

    // UpdateInputState.
    private IEnumerable<bool> UpdateInput()
    {
        while (!TakeTurn())
            yield return true;
        if (_exitRequested)
        {
            foreach (var _ in ConfirmExit())
                yield return true;
        }
        Input.Update(Now);
        _exitRequested = _exitKey;   // down until "Really Quit?" flushes it
    }

    // ConfirmExit and DoConfirmExit: _abort for Yes.
    private IEnumerable<bool> ConfirmExit()
    {
        Input.SetDefaultRepeat(Now);
        Quit = new QuitConfirm(fromGameMenu: false);
        Drawing?.Invoke(MeleePickDraw.Confirm, -1);
        FlushInput();
        var answer = QuitOutcome.None;
        while (answer is QuitOutcome.None)
        {
            while (!TakeTurn())
                yield return true;
            Input.Update(Now);
            if (_abort)
                answer = QuitOutcome.Yes;   // something else ended it
            else
            {
                answer = AnswerQuit(Quit, Input, _sounds);
                if (answer is QuitOutcome.Moved)
                {
                    answer = QuitOutcome.None;
                    Drawing?.Invoke(MeleePickDraw.ConfirmAnswer, -1);
                }
            }
            Now += ConfirmSleep;
        }
        Drawing?.Invoke(MeleePickDraw.ConfirmLeft, -1);
        Quit = null;
        _abort |= answer is QuitOutcome.Yes;
        FlushInput();
        _exitRequested = false;
        Input.SetDefaultRepeat(Now);
    }

    /// <summary>
    /// A turn of DoConfirmExit's loop, its keys updated: what they answer (<see cref="QuitOutcome.Moved"/>: the other
    /// answer lit), its sound added. The setup screen's "Really Quit?" goes by it too (<see cref="MeleeHost"/>).
    /// </summary>
    internal static QuitOutcome AnswerQuit(QuitConfirm quit, MenuInput input, ICollection<MenuSound> sounds)
    {
        if (input.IsPulsed(MenuKeys.Select))
        {
            sounds.Add(MenuSound.Success);
            return quit.Press(MenuKey.Select);
        }
        if (input.IsPulsed(MenuKeys.Cancel))
            return quit.Press(MenuKey.Cancel);
        if ((input.Pulsed & (MenuKeys.Left | MenuKeys.Right)) == 0)
            return QuitOutcome.None;
        sounds.Add(MenuSound.Move);
        return quit.Press(MenuKey.Left);
    }

    private void FlushInput()
    {
        Input.Flush();
        _exitKey = false;
    }

    private void FrameSound()
    {
        if (Input.FrameSound() is MenuSound sound)
            _sounds.Add(sound);
    }

    // GetInitialMeleeStarShips, GetNextMeleeStarShip and GetMeleeStarShips: _abort if the melee is given up.
    private IEnumerable<bool> Pick()
    {
        for (int side = 0; side < _sides.Length; ++side)
        {
            var s = _sides[side];
            s.Selecting = _melee.Picking.Contains(side);
            if (!s.Selecting)
                continue;
            s.Done = false;
            s.Lost = Lost(side);
            if (s.Moved?.Lost != s.Lost)
                s.Moved = null;   // an earlier pick's
            s.Picker = _melee.Picker(side);
            Begin(s);
        }
        if (!_opened)
        {
            _opened = true;
            Drawing?.Invoke(MeleePickDraw.Screen, -1);
            DrawBoxes(all: true);
            _fadedIn = Now + FadeTime;
            _state = MeleePickState.FadeIn;
            while (Now < _fadedIn)
                yield return true;
        }
        else
            DrawBoxes(all: false);
        _state = MeleePickState.Pick;
        // GetPlayerOrder's: the top side first.
        for (int side = MeleeBattle.Top; side >= MeleeBattle.Bottom; --side)
        {
            var s = _sides[side];
            if (!s.Selecting)
                continue;
            s.Since = Now;
            s.Picker = _melee.Picker(side);   // it may have changed in the fade
            if (s.Picker != MeleePicker.Elsewhere)
                s.Moved = null;
            Drawing?.Invoke(MeleePickDraw.FlashStart, side);
        }
        Input.SetDefaultRepeat(Now);

        // DoInput with DoGetMelee, whose first turn does nothing.
        foreach (var _ in UpdateInput())
            yield return true;
        FrameSound();
        Input.SetMenuSounds(MenuPair.None);
        bool picking = true;
        while (picking)
        {
            foreach (var _ in UpdateInput())
                yield return true;
            FrameSound();
            for (int side = 0; side < _sides.Length; ++side)
            {
                if (_sides[side] is { Selecting: true, Done: false })
                    Drawing?.Invoke(MeleePickDraw.Flash, side);
            }
            Now += PickSleep;
            HearElsewhere();
            picking = false;
            for (int side = 0; side < _sides.Length && !_abort; ++side)
            {
                var s = _sides[side];
                if (!s.Selecting || s.Done)
                    continue;
                var keys = s.Picker switch
                {
                    MeleePicker.Here => Input.BattlePulsed(KeySet?.Invoke(side) ?? side),
                    MeleePicker.Computer when Now >= s.Since + ComputerDelay => BattleInput.Weapon,   // always at "?"
                    _ => BattleInput.None,
                };
                if ((keys & BattleInput.Weapon) != 0 && (s.Row, s.Column) == (1, Columns))
                {
                    foreach (var _ in ConfirmExit())
                        yield return true;
                }
                else
                    ProcessInput(side, s, keys);
                if (s.Done)
                    Drawing?.Invoke(MeleePickDraw.FlashEnd, side);
                else
                    picking = true;
            }
            if (_abort)
                break;
        }
        for (int side = 0; side < _sides.Length; ++side)
        {
            if (_sides[side] is { Selecting: true, Done: false })
                Drawing?.Invoke(MeleePickDraw.FlashEnd, side);
            _sides[side].Selecting = false;
        }
        _state = MeleePickState.Battle;
    }

    private void DrawBoxes(bool all)
    {
        for (int side = 0; side < _sides.Length; ++side)
        {
            if (all || _sides[side].Selecting)
                Drawing?.Invoke(MeleePickDraw.Box, side);
        }
    }

    // A side's cursor on "?", its wait begun.
    private void Begin(Cursor s)
    {
        s.Row = 0;
        s.Column = Columns;
        s.Since = Now;
    }

    // netInput's place: what the sides picked for elsewhere have done, and whether a side has someone else to pick for it.
    private void HearElsewhere()
    {
        if (_left)
            return;   // nobody picks any more: no pick was made
        for (int side = 0; side < _sides.Length; ++side)
        {
            var s = _sides[side];
            if (!s.Selecting || s.Done)
                continue;
            if (!_melee.Picking.Contains(side) || Lost(side) != s.Lost)
            {
                // Its pick is made; asked already for the next (the battle went on elsewhere under "Really Quit?" here), it's this one that's over.
                // updateMeleeSelection. UQM leaves its flash as it stands (DoGetMelee ends only a flash whose side is done in its own turn).
                s.Done = true;
                _sounds.Add(MenuSound.Success);
                continue;
            }
            var picker = _melee.Picker(side);
            if (picker != s.Picker)
            {
                Drawing?.Invoke(MeleePickDraw.FlashEnd, side);
                s.Picker = picker;
                s.Moved = null;
                if (picker is MeleePicker.Computer or MeleePicker.ComputerElsewhere)
                    Begin(s);
                Drawing?.Invoke(MeleePickDraw.FlashStart, side);
            }
            if (s.Moved is { } to)
            {
                s.Moved = null;
                if ((to.Row, to.Column) != (s.Row, s.Column))
                {
                    (s.Row, s.Column) = (to.Row, to.Column);
                    Drawing?.Invoke(MeleePickDraw.FlashMoved, side);
                }
            }
        }
    }

    // SelectShip_processInput, but for Exit.
    private void ProcessInput(int side, Cursor s, BattleInput keys)
    {
        if ((keys & BattleInput.Weapon) != 0)
        {
            // setShipSelected: a slot without a ship, or whose ship is crossed out, is refused without a sound.
            if (_melee.Pick(side, s.Column == Columns ? null : s.Row * Columns + s.Column))
            {
                s.Done = true;
                _sounds.Add(MenuSound.Success);
            }
            return;
        }
        int row = s.Row, column = s.Column;
        if ((keys & BattleInput.Left) != 0)
            column = column == 0 ? Columns : column - 1;
        else if ((keys & BattleInput.Right) != 0)
            column = column == Columns ? 0 : column + 1;
        if ((keys & BattleInput.Thrust) != 0)
            row = row == 0 ? Rows - 1 : row - 1;
        else if ((keys & BattleInput.Down) != 0)
            row = row == Rows - 1 ? 0 : row + 1;
        if ((row, column) == (s.Row, s.Column))
            return;
        (s.Row, s.Column) = (row, column);
        _sounds.Add(MenuSound.Move);
        Drawing?.Invoke(MeleePickDraw.FlashMoved, side);
    }

    // MeleeGameOver. It ends with _abort if the melee was quit.
    private IEnumerable<bool> GameOver()
    {
        _state = MeleePickState.Over;
        DrawBoxes(all: true);
        long until = Now + OverTime;
        // A key that ended the battle's last turn doesn't end this: it must stop pulsing first.
        bool pressed = (Input.Pulsed & (MenuKeys.Select | MenuKeys.Cancel)) != 0, seen = false, ended = false;
        while (!_abort && !ended)
        {
            foreach (var _ in UpdateInput())
                yield return true;
            bool key = (Input.Pulsed & (MenuKeys.Select | MenuKeys.Cancel)) != 0;
            seen |= key && !pressed;
            pressed &= key;
            ended = OverDone?.Invoke(seen) ?? seen;
            ended |= !Follows && Now >= until && Enumerable.Range(0, _sides.Length).All(side => _melee.Picker(side) is MeleePicker.Computer or MeleePicker.ComputerElsewhere);
        }
    }
}
