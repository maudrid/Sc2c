// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Net;

namespace Crateris.Core.Melee;

/// <summary>
/// Super Melee as a guest runs and shows it (stage 6d item 8), following the
/// host's (<see cref="MeleeHost"/>): the setup screen is the guest's own, its
/// cursor, its list of teams and its files theirs, over the host's setup; the
/// picks and the game over run here too, each guest with their own keys and
/// "Really Quit?"; the battle's frames are the host's, shown as they come.
///
/// What the guest does goes to the host as requests (<see cref="TakeRequests"/>),
/// which it checks; a change to their own team shows at once, and stays over
/// what the host sends until the host has dealt with it. Their keys go every
/// frame (<see cref="Keys"/>). What the host sends comes in by
/// <see cref="ReceiveState"/> and <see cref="ReceiveFrame"/>, whichever comes
/// first or late.
/// </summary>
public sealed class MeleeGuest : MeleeSession
{
    /// <summary>How long a pick sent waits for the host to take it before the pick opens again, in ticks: it always does, or has another to pick for the side.</summary>
    public const int PickWait = 5 * FrameTicks * 24;

    private readonly ShipDescriptions _ships;
    private readonly MeleeSetup _first;        // the setup the screen was made with
    private readonly MeleeSetup? _opened;      // that, if it's the guest's own last one
    private readonly List<byte[]> _requests = new();
    private readonly List<(int Number, MeleeEdit Edit)> _pending = new();   // changes made here the host hasn't dealt with
    private MeleeSetup? _own;                  // _opened with the teams of a side of the guest's alone, as the host took their changes
    private int _sent, _confirmSent = -1;      // the requests made, and which one confirmed the battle last
    private bool _confirming;                  // as the host was last told
    private MeleeState? _state;
    private MeleeFrame? _incoming;             // the last frame received
    private int _frameNumber = -1, _keysNumber;
    private int _heardNotices;
    private Copy? _battle;
    private int _battleNumber, _frames;        // the battle on here, and the frames of it shown
    private bool _pausedQuit, _pausedQuitUp;   // F10 in the host's pause: "Really Quit?" is asked all the same
    private bool _sentSeen, _ended;
    private bool _open;                        // it has had a turn with the host's melee known: its screen has opened

    /// <param name="setup">The guest's own setup screen, opened with their own last setup, or any if they've none.</param>
    /// <param name="ships">The ships: what they cost.</param>
    /// <param name="own">Whether that setup is the guest's last one: they bring its team to a side they take from the computer.</param>
    public MeleeGuest(MeleeSetupScreen setup, ShipDescriptions ships, bool own = true) : base(setup)
    {
        _ships = ships;
        _first = setup.Setup;
        _own = _opened = own ? _first : null;
        setup.MayEdit = place => Table[place].Has(You);
        setup.MayConfirm = () => Table.Plays(You);
        setup.Held = () => true;   // the host starts it
        setup.Attract = () => false;
        setup.Controls = place =>
        {
            Send(Table[place].Has(You) ? new MeleeRequest.Stand(place) : new MeleeRequest.Sit(place, SecondName));
            return null;
        };
    }

    /// <summary>The name of a second player at this keyboard, or null (<see cref="MeleePlayer.Second"/>): told to the host with each side taken.</summary>
    public string? SecondName { get; init; }

    private static readonly MeleeTable Nobody = new(Array.Empty<MeleePlayer>(), new MeleeSeats(MeleeControl.Standard, Array.Empty<int>()),
        new MeleeSeats(MeleeControl.Standard, Array.Empty<int>()), Array.Empty<int>());

    public override MeleeTable Table => _state?.Table ?? Nobody;

    public override int You => _state?.You ?? -1;

    /// <summary>
    /// The guest's own setup, with the teams they've changed here as they
    /// last changed them: a side of theirs alone's, one shared with others
    /// being theirs too. A change on its way to the host counts.
    /// </summary>
    public override MeleeSetup Kept => Changed ?? _first;

    public override bool SetupChanged => Changed is { } now && now != _opened;

    private MeleeSetup? Changed => _pending.Aggregate(_own, (own, p) => Alone(p.Edit.Side) ? OwnWith(own, p.Edit.Side, Setup.Setup) : own);

    private bool Alone(MeleePlace place) => Alone(Table, place);

    private bool Alone(MeleeTable table, MeleePlace place) => table[place].Players is [var only] && only == You;

    // A side's team the guest's own.
    private MeleeSetup OwnWith(MeleeSetup? own, MeleePlace place, MeleeSetup from)
    {
        own ??= _first;
        return own.With(place, own[place] with { Team = from[place].Team });
    }

    public override bool Open => _open;

    protected override bool BattleOver => _battle!.Over;

    public override bool Fighting => Phase == MeleePhase.Battle && Pick!.State == MeleePickState.Battle && _frames > 0
        && _incoming is { Over: false, Bottom.Picking: false, Top.Picking: false };

    public override int BattleNumber => Phase is MeleePhase.Battle or MeleePhase.FromBattle ? _battleNumber : _state?.Battle ?? 1;

    public override (uint Seed, int Frames) BattleSoFar => (0, _frames);

    /// <summary>Black until the host's melee is known, and then as any.</summary>
    public override double Black => _state is null ? 1 : base.Black;

    protected override int? PlayerOf(int side) => _incoming is { } f && f.Battle == _battleNumber ? f[side].Player : null;

    // ------------------------------------------------------------ to the host

    private void Send(MeleeRequest request)
    {
        ++_sent;
        _requests.Add(MeleeCodec.Encode(request));
    }

    /// <summary>What the guest has asked since last taken, in order: to go to the host reliably.</summary>
    public IReadOnlyList<byte[]> TakeRequests()
    {
        var requests = _requests.ToArray();
        _requests.Clear();
        return requests;
    }

    /// <summary>The guest's keys now (<see cref="MeleeKeys"/>): to go to the host unreliably every frame, whatever the melee is doing.</summary>
    public byte[] Keys()
    {
        bool flying = Fighting && !Paused;
        MeleeSideKeys Side(int side) => PlayerOf(side) != You || Phase != MeleePhase.Battle ? new MeleeSideKeys(BattleInput.None, null)
            : new MeleeSideKeys(flying ? Input.BattleCurrent(KeySetOf(side)) : BattleInput.None,
                Pick!.CursorOf(side) is var (row, column, _) ? (row, column) : null);
        var keys = new MeleeKeys(++_keysNumber, Phase == MeleePhase.Battle ? _battleNumber : 0, _frames, Side(MeleeBattle.Bottom), Side(MeleeBattle.Top));
        return MeleeCodec.Encode(keys);
    }

    // ------------------------------------------------------------ from the host

    private string? _welcome;

    /// <summary>The host's welcome, said until the guest has a side, for a while at most: it says how they get one.</summary>
    public void Welcomed(string words)
    {
        _welcome = words;
        Notify(words, 12);
    }

    /// <summary>The melee as it stands (<see cref="MeleeState"/>); an <see cref="InvalidDataException"/> for one that isn't, nothing changed.</summary>
    public void ReceiveState(byte[] data)
    {
        var state = MeleeCodec.DecodeState(data);
        if (Phase == MeleePhase.Closed)
            return;
        var before = _state;
        _state = state;
        if (before is null)
        {
            Fade(toBlack: false);
            Due = Now;
        }
        foreach (var notice in state.Notices)
        {
            if (notice.Number <= _heardNotices)
                continue;
            _heardNotices = notice.Number;
            Notify(notice.Text);
        }
        if (_welcome is { } welcome && state.Table.Plays(You))
        {
            Unsay(welcome);
            _welcome = null;
        }
        bool confirming = Setup.State == MeleeSetupState.Confirm;
        var handled = _pending.Where(p => p.Number <= state.Handled).Select(p => p.Edit).ToArray();
        _pending.RemoveAll(p => p.Number <= state.Handled);
        var setup = state.Setup;
        foreach (var (_, edit) in _pending)
        {
            if (state.Table[edit.Side].Has(You))
                setup = edit.Of(setup);
        }
        Setup.Apply(setup);
        foreach (var place in handled.Select(e => e.Side).Distinct())
        {
            // (Hers alone till now: the host may have taken the change together with her leaving the side, or another's coming to it.)
            if (Alone(place) || before is not null && Alone(before.Table, place)
                && handled.Aggregate(before.Setup, (s, e) => e.Of(s))[place].Team.Equals(state.Setup[place].Team))
                _own = OwnWith(_own, place, state.Setup);
        }
        BringOwnTeams(before);
        // The host's word on the confirmation: one it had, and hasn't now, has been taken back.
        if (Setup.State == MeleeSetupState.Confirm && state.Phase == MeleePhase.Setup && _confirming && state.Handled >= _confirmSent
            && !state.Table.Confirmed.Contains(You))
            Setup.TakeBack();
        if (confirming && Setup.State != MeleeSetupState.Confirm)
            SayChanged(state.ChangedBy);
    }

    // A side taken from the computer has the guest's own last team, as each side of UQM's netmelee keeps its own.
    private void BringOwnTeams(MeleeState? before)
    {
        if (_own is null || _state!.Phase != MeleePhase.Setup)
            return;
        foreach (var place in new[] { MeleePlace.Top, MeleePlace.Bottom })
        {
            if (Alone(place) && before?.Table[place].Has(You) == false
                && !_own[place].Team.IsEmpty && !_own[place].Team.Equals(Setup.Setup[place].Team))
                Edit(new MeleeEdit.Team(place, _own[place].Team), apply: true);
        }
    }

    // A change to a team of the guest's: the host's to know, and theirs to keep once it has taken it.
    private void Edit(MeleeEdit edit, bool apply)
    {
        Send(new MeleeRequest.Edit(edit));
        _pending.Add((_sent, edit));
        if (apply)
            Setup.Apply(edit);
    }

    /// <summary>A frame of the battle (<see cref="MeleeFrame"/>), one late dropped; an <see cref="InvalidDataException"/> for one that isn't.</summary>
    public void ReceiveFrame(byte[] data)
    {
        var frame = MeleeCodec.DecodeFrame(data);
        if (frame.Number <= _frameNumber || Phase == MeleePhase.Closed)
            return;
        _frameNumber = frame.Number;
        _incoming = frame;   // (one without the battle's picture is of a frame this guest has shown, and said so)
        if (Phase == MeleePhase.Battle && frame.Battle == _battleNumber && frame.Frames > _frames)
            Due = Math.Min(Due, Now);   // shown now, not at the next turn's own time
    }

    protected override void BeforeTurns()
    {
        if (_pausedQuit)
        {
            _pausedQuitUp |= Quit is not null;
            if (_pausedQuitUp && Quit is null)
                _pausedQuit = _pausedQuitUp = false;
        }
        bool paused = !_pausedQuit && Phase == MeleePhase.Battle && _state!.Phase == MeleePhase.Battle && Quit is null
            && _incoming is { Paused: true } f && f.Battle == _battleNumber;
        if (Paused && !paused)
            Input.Flush();   // the keys of the pause forgotten
        Paused = paused;
    }

    /// <summary>F10: as anywhere, and in the host's pause too, whose picture goes for "Really Quit?" to be asked: a guest can always leave.</summary>
    public override void AskQuit()
    {
        if (Paused)
        {
            _pausedQuit = true;
            Paused = false;
        }
        base.AskQuit();
    }

    // ------------------------------------------------------------ time

    protected override void Turn()
    {
        if (_state is null)
        {
            Due = Now + SetupSleep;
            return;
        }
        _open = true;
        if (Follow())
            return;
        switch (Phase)
        {
            case MeleePhase.Setup:
                SetupTurn();
                break;
            case MeleePhase.Battle:
                BattleTurn();
                break;
            default:   // black, until the host goes on
                Due = Now + PickSleep;
                break;
        }
    }

    private const int PickSleep = MeleePickScreen.PickSleep;

    // The phase brought to the host's, a step at a time: whether that was this turn.
    private bool Follow()
    {
        var to = _state!.Phase;
        if (Phase == MeleePhase.Battle && (to != MeleePhase.Battle || _state.Battle != _battleNumber))
        {
            LeaveBattle();
            return true;
        }
        if (Phase == MeleePhase.Setup && to != MeleePhase.Setup)
        {
            _confirming = false;
            ToBattle();
            Due = Now;
            return true;
        }
        if (Phase == MeleePhase.ToBattle && to == MeleePhase.FromBattle)
            Phase = MeleePhase.FromBattle;   // (it joined as one ended)
        if (Phase is MeleePhase.ToBattle or MeleePhase.FromBattle && to == MeleePhase.Setup)
        {
            _battle = null;
            BackToSetup();
            return true;
        }
        if (Phase is MeleePhase.ToBattle or MeleePhase.FromBattle && to == MeleePhase.Battle && _incoming?.Battle == _state.Battle)
        {
            StartBattle(_incoming);
            BattleTurn();
            return true;
        }
        return false;
    }

    // The host's battle opens here, at its first frame's message: from its start, or, for a guest who joined in it, as it is.
    private void StartBattle(MeleeFrame first)
    {
        _battleNumber = first.Battle;
        _frames = 0;
        _sentSeen = _ended = _pausedQuit = _pausedQuitUp = false;
        Shown = null;
        _battle = new Copy(this, _state!.Fighting!);
        _battle.Take(first);
        Pick = new MeleePickScreen(_battle, Now, underway: first.Frames > 0 || first.Over, input: Input)
        {
            KeySet = KeySetOf, Follows = true, OverDone = OverDone,
        };
        Phase = MeleePhase.Battle;
        AskAsItStarts();
        Fade(toBlack: false);
        Log($"Melee: battle {_battleNumber}: \"{_battle.Team(MeleeBattle.Top).Name}\" against \"{_battle.Team(MeleeBattle.Bottom).Name}\"");
        TellBattleStarted();
    }

    private void BattleTurn()
    {
        var (battle, pick) = (_battle!, Pick!);
        // The battle's new frame first, with the picture as it is: what comes after it (a pick, the game over) is the next turn's.
        if (pick.State == MeleePickState.Battle && _incoming is { Shown: { } shown } f && f.Battle == _battleNumber && f.Frames > _frames)
        {
            _frames = f.Frames;
            Shown = shown;
            Due = Now;
            return;
        }
        if (_incoming!.Battle == _battleNumber)
        {
            battle.Take(_incoming);
            for (int side = 0; side < 2; ++side)
            {
                if (_incoming[side].Cursor is var (row, column))
                    pick.MoveCursor(side, row, column);
            }
        }
        if (_ended)
        {   // the host's to end, once it has heard
            Due = Now + PickSleep;
            return;
        }
        bool fighting = pick.State == MeleePickState.Battle;
        pick.Step(Now);
        AddSounds(pick.Sounds);
        switch (pick.State)
        {
            case MeleePickState.Ended:
                _ended = true;
                Due = Now + PickSleep;
                if (pick.Outcome == MeleePickOutcome.GivenUp && InTheBattle)
                    Send(new MeleeRequest.GiveUp(_battleNumber));
                else
                    Close();   // one who watches leaves, and anyone at the game over (as UQM's Yes there)
                break;
            case MeleePickState.Battle:
                Due = fighting ? pick.Due + FrameTicks : Now;
                break;
            case MeleePickState.Over:
                Due = Math.Max(pick.Due, Now + PickSleep);
                break;
            default:
                Due = pick.Due;
                break;
        }
    }

    // Whether the guest is on a side of the battle: as they were as it started (nobody takes one in it).
    private bool InTheBattle => Table.Plays(You) && _state!.Phase != MeleePhase.Setup;

    // A key pressed on the game over: the host is told, once, and ends it.
    private bool OverDone(bool pressed)
    {
        if (pressed && !_sentSeen && InTheBattle)
        {
            _sentSeen = true;
            Send(new MeleeRequest.Seen(_battleNumber));
        }
        return false;
    }

    private void LeaveBattle()
    {
        var battle = _battle!;
        var outcome = _state!.Outcome;
        int? winner = outcome == MeleePickOutcome.GivenUp ? null
            : new[] { MeleeBattle.Bottom, MeleeBattle.Top }.Where(side => battle.Value(side) > 0).ToArray() is [var one] ? one : null;
        Shown = null;
        AddResult(battle, outcome, winner, side => PlayerOf(side) is int p ? p == You ? MeleeControl.Human : MeleeControl.Guest : MeleeControl.Good);
        Phase = MeleePhase.FromBattle;
        Fade(toBlack: true);
        Due = Now;
    }

    // ------------------------------------------------------------ the setup screen

    protected override void SetupStepped()
    {
        if (Setup.Refused)
            Say(Table.Plays(You) ? NotYours : Watching);
        foreach (var edit in Setup.Edits)
            Edit(edit, apply: false);
        bool confirming = Setup.State == MeleeSetupState.Confirm;
        if (confirming == _confirming)
            return;
        _confirming = confirming;
        Send(confirming ? new MeleeRequest.Confirm(_state!.Revision) : new MeleeRequest.Unconfirm());
        if (confirming)
            _confirmSent = _sent;
    }

    // ------------------------------------------------------------ the battle, as its picks see it

    /// <summary>
    /// The host's battle as the picks here see it: as the last frame's
    /// message has it, but that a side this guest has picked for isn't
    /// picking any more, until the host has it so too.
    /// </summary>
    private sealed class Copy : IMeleePicks
    {
        private readonly MeleeGuest _guest;
        private readonly IReadOnlyList<MeleeTeam> _teams;
        private readonly (int Number, long At)?[] _picked = new (int, long)?[2];
        private MeleeFrame _now = null!;
        private int[] _picking = Array.Empty<int>();

        public Copy(MeleeGuest guest, IReadOnlyList<MeleeTeam> teams) => (_guest, _teams) = (guest, teams);

        public void Take(MeleeFrame frame)
        {
            _now = frame;
            // GetPlayerOrder's: the top side first.
            _picking = new[] { MeleeBattle.Top, MeleeBattle.Bottom }.Where(side => frame[side].Picking && !Picked(side)).ToArray();
        }

        private bool Picked(int side) => _picked[side] is var (number, at) && _now[side].Picks == number && _now[side].Player == _guest.You
            && _guest.Now - at < PickWait;

        public IReadOnlyList<int> Picking => _picking;

        public MeleePicker Picker(int side) => _now[side].Player is not int player ? MeleePicker.ComputerElsewhere
            : player == _guest.You ? MeleePicker.Here : MeleePicker.Elsewhere;

        public MeleeTeam Team(int side) => _teams[side];

        public int StartingValue(int side) => _teams[side].Value(_guest._ships);

        public int Value(int side) => Enumerable.Range(0, MeleeTeam.Slots).Where(slot => !CrossedOut(side, slot)).Sum(slot => _teams[side][slot].Cost(_guest._ships));

        public bool CrossedOut(int side, int slot) => (_now[side].Crossed & 1 << slot) != 0;

        public bool Pick(int side, int? slot)
        {
            if (!_picking.Contains(side) || slot is int s && (_teams[side][s] == MeleeShip.None || CrossedOut(side, s)))
                return false;
            _picked[side] = (_now[side].Picks, _guest.Now);
            _picking = _picking.Where(p => p != side).ToArray();
            _guest.Send(new MeleeRequest.Pick(_guest._battleNumber, side, _now[side].Picks, slot));
            return true;
        }

        public bool Over => _now.Over;
    }
}
