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
using Crateris.Core.Session;
using Crateris.Core.World;

namespace Crateris.Core.Melee;

/// <summary>
/// Super Melee as its host runs it (stage 6d item 6: Melee and StartMelee of
/// melee.c, and the battle's loop), beside <see cref="HostSession"/>, which
/// runs a story game: the melee itself, its battles seeded and fought here.
///
/// A side is the host's, the computer's, or guests' (item 8, in
/// <c>MeleeHost.Guests.cs</c>): they join it, take sides, change their teams,
/// confirm the battle, pick and fly by their messages, each checked here, and
/// are sent the melee as it stands and the battle's frames.
/// </summary>
public sealed partial class MeleeHost : MeleeSession, IHosted
{
    private readonly BattleKit _kit;
    private readonly Func<uint> _seed;
    private readonly HostConnections _connections;
    private long _resumeBy = -1;   // a pause lifted: its wait for the keys ends by then
    private readonly MeleeSetup _opened;
    private MeleeSetup? _confirmed;   // what Battle! was confirmed with: the battle's, whatever is changed in the fade to it
    private uint _battleSeed;
    private int _frames;
    private bool _picked;             // a pick is under way: once it's made its sound is waited for
    private bool _soundWait;          // that wait (WaitForSoundEnd)
    private MeleeBattleView? _view;

    /// <param name="setup">The setup screen, opened at time 0.</param>
    /// <param name="kit">The battles' ships and graphics.</param>
    /// <param name="seed">Each battle's seed; none: this machine's clock's.</param>
    public MeleeHost(MeleeSetupScreen setup, BattleKit kit, Func<uint>? seed = null) : base(setup)
    {
        _opened = setup.Setup;
        _kit = kit;
        _seed = seed ?? (() => unchecked((uint)Environment.TickCount64));
        _connections = new HostConnections(this, Log);
        OpenTable();
    }

    /// <summary>The setup as it stands, but for what's guests' own (question 42): a side they have is the computer's, as before them, and a team they changed or brought as the host last had it.</summary>
    public override MeleeSetup Kept
    {
        get
        {
            MeleeSide Side(MeleePlace place)
            {
                var side = Setup.Setup[place];
                return new MeleeSide(side.Control == MeleeControl.Guest ? _table[place].Computer : side.Control,
                    _hostsTeams.GetValueOrDefault(place) ?? side.Team);
            }
            return new MeleeSetup(Side(MeleePlace.Top), Side(MeleePlace.Bottom));
        }
    }

    public override bool SetupChanged => Kept != _opened;

    /// <summary>The battle, from its start until the setup screen opens again.</summary>
    public MeleeBattle? Battle { get; private set; }

    protected override bool BattleOver => Battle!.Over;

    public override bool Fighting => Phase == MeleePhase.Battle && Pick!.State == MeleePickState.Battle && !_soundWait;

    public override int BattleNumber => BattlesOver + (Phase == MeleePhase.FromBattle ? 0 : 1);

    public override (uint Seed, int Frames) BattleSoFar => (_battleSeed, _frames);

    // ------------------------------------------------------------ time

    protected override void Turn()
    {
        if (_resumeBy >= 0 && !Resumed())
            return;
        switch (Phase)
        {
            case MeleePhase.Setup:
                SetupTurn();
                break;
            case MeleePhase.ToBattle:
                if (SoundPlaying?.Invoke(true) == true)
                {   // StartMelee's WaitForSoundEnd
                    Due = Now + SoundSleep;
                    break;
                }
                StartBattle();
                BattleTurn();
                break;
            case MeleePhase.Battle:
                BattleTurn();
                break;
            case MeleePhase.FromBattle:
                Battle = null;
                BackToSetup();
                break;
        }
    }

    protected override void SetupStepped()
    {
        FollowSetup();
        if (Setup.State != MeleeSetupState.Battle)
            return;
        _confirmed = Setup.Setup;
        _turns = TurnsOf(_table);
        _ready.Clear();   // they were for this battle: the next is confirmed anew
        ToBattle();
    }

    // ------------------------------------------------------------ the battle

    // StartMelee, its fade over.
    private void StartBattle()
    {
        _battleSeed = _seed();
        _frames = 0;
        Battle = MeleeBattle.Start(_confirmed!, _kit, _battleSeed);
        _view = new MeleeBattleView(Battle, BattleNumber);
        _heard.Clear();
        _seen.Clear();
        Array.Clear(_asked);   // (a battle given up in a pick leaves it asked)
        _givenUpBy = null;
        _overSince = null;
        Pick = new MeleePickScreen(Battle, Now, input: Input) { KeySet = KeySetOf, OverDone = OverDone };
        AskAsItStarts();
        _picked = _soundWait = false;
        Phase = MeleePhase.Battle;
        Fade(toBlack: false);
        TakeTurns();
        var (top, bottom) = (Battle.Sides[MeleeBattle.Top], Battle.Sides[MeleeBattle.Bottom]);
        Log($"Melee: \"{top.Team.Name}\" ({top.Control}, {top.StartingValue}) against \"{bottom.Team.Name}\" "
            + $"({bottom.Control}, {bottom.StartingValue}), seed {_battleSeed}");
        TellBattleStarted();
    }

    // Battle: a turn of the picks' screen, and the frame it lets through. A pick made is heard to its end first
    // (GetMeleeStarShips' WaitForSoundEnd), the keys then read anew.
    private void BattleTurn()
    {
        var (battle, pick) = (Battle!, Pick!);
        if (_soundWait && SoundPlaying?.Invoke(false) == true)
        {
            Due = Now + SoundSleep;
            return;
        }
        _soundWait = false;
        if (pick.State == MeleePickState.Ended)
        {   // given up in a pick, its Yes heard to its end
            BattleEnds(battle, pick.Outcome);
            return;
        }
        _picked |= battle.Picking.Count > 0;
        pick.Step(Now);
        AddSounds(pick.Sounds);
        switch (pick.State)
        {
            case MeleePickState.Ended when _picked && pick.Outcome == MeleePickOutcome.GivenUp:
                _soundWait = true;   // GetMeleeStarShips waits whether a ship was picked or not
                Due = Math.Max(pick.Due, Now);
                break;
            case MeleePickState.Ended:
                BattleEnds(battle, pick.Outcome);
                break;
            case MeleePickState.Battle when _picked && battle.Picking.Count == 0:
                _picked = false;
                _soundWait = true;
                Due = Math.Max(pick.Due, Now);
                break;
            case MeleePickState.Battle when battle.Picking.Count == 0 && !battle.Over:
                battle.Step(KeysOf);
                ++_frames;
                Shown = _view!.Snapshot();
                KeepSounds();
                TakeTurns();
                Due = pick.Due + FrameTicks;
                break;
            case MeleePickState.Over or MeleePickState.Battle:
                Due = Math.Max(pick.Due, Now + MeleePickScreen.PickSleep);
                break;
            default:
                Due = pick.Due;
                break;
        }
    }

    private void BattleEnds(MeleeBattle battle, MeleePickOutcome outcome)
    {
        var winner = battle.Winner;   // before the ships are freed: one given up has none
        battle.Battle.UninitShips();
        Shown = null;
        AddResult(battle, outcome, winner?.Number, side => battle.Sides[side].Control);
        if (outcome == MeleePickOutcome.Quit)
        {
            Close();
            return;
        }
        if (outcome == MeleePickOutcome.GivenUp && _givenUpBy is null && Hosted)
            Tell($"{_table.NameOf(MeleeTable.Host)} gave up the battle.");
        Phase = MeleePhase.FromBattle;
        Fade(toBlack: true);
        Due = Now + FadeTime;
    }

    // ------------------------------------------------------------ the pause

    /// <summary>
    /// The pause key: the pause, or its end. UQM's setup screen, the fades
    /// round a battle and "Really Quit?" can't be paused: false, nothing changed. As it ends the keys
    /// held are waited for to be let go, for a quarter of a second at most,
    /// then forgotten.
    /// </summary>
    public override bool TogglePause()
    {
        if (Paused)
        {
            Paused = false;
            _resumeBy = Now + ResumeTime;
            return true;
        }
        if (_resumeBy >= 0 || Phase != MeleePhase.Battle || Quit is not null)
            return false;
        return Paused = true;
    }

    // A turn of WaitForNoInput, then the keys flushed (F10 pressed before the pause or in this wait is still asked): whether it's over, the game going on.
    private bool Resumed()
    {
        Input.Update(Now);
        if (Input.AnyCurrent && Now < _resumeBy)
        {
            Due = Now + MenuInput.OneSecond / 40;
            return false;
        }
        _resumeBy = -1;
        Input.Flush();
        return true;
    }
}
