// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/melee.c,
// pickmele.c, src/uqm/build.c), Copyright the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
using Crateris.Core.Combat;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Melee;

/// <summary>Where a melee's host is (<see cref="MeleeHost"/>).</summary>
public enum MeleePhase
{
    /// <summary>The setup screen (<see cref="MeleeHost.Setup"/>), or "Really Quit?" over it.</summary>
    Setup,
    /// <summary>It fades to black, the battle about to start.</summary>
    ToBattle,
    /// <summary>The battle with its picks and its game over (<see cref="MeleeHost.Pick"/>, <see cref="MeleeHost.Battle"/>).</summary>
    Battle,
    /// <summary>The battle fades to black, the setup screen about to open again.</summary>
    FromBattle,
    /// <summary>Super Melee is left: back to the main menu.</summary>
    Closed,
}

/// <summary>How a side came out of a battle.</summary>
/// <param name="Control">Who had it as the battle ended.</param>
/// <param name="Team">Its team's name.</param>
/// <param name="StartingValue">What its fleet cost as the battle started.</param>
/// <param name="Value">What its ships left cost.</param>
/// <param name="Left">Its ships left, by their slots.</param>
/// <param name="Lost">Its ships lost, by their slots.</param>
public sealed record MeleeSideResult(MeleeControl Control, string Team, int StartingValue, int Value,
    IReadOnlyList<MeleeShip> Left, IReadOnlyList<MeleeShip> Lost);

/// <summary>A battle as it ended.</summary>
/// <param name="Seed">What everything random in it came from.</param>
/// <param name="Frames">How many frames it lasted.</param>
/// <param name="Outcome">How it ended.</param>
/// <param name="Winner">The side's number (<see cref="MeleeBattle.Bottom"/>, <see cref="MeleeBattle.Top"/>), or null: neither has a ship left, or it was given up.</param>
/// <param name="Sides">Both sides, by their numbers.</param>
public sealed record MeleeResult(uint Seed, int Frames, MeleePickOutcome Outcome, int? Winner, IReadOnlyList<MeleeSideResult> Sides);

/// <summary>
/// Super Melee as its host runs it (stage 6d item 6: Melee and StartMelee of
/// melee.c, and the battle's loop), beside <see cref="HostSession"/>, which
/// runs a story game: the setup screen, its battle with the picks and the
/// game over, and back to the setup screen, until it's quit. It owns the
/// time: <see cref="Advance"/> takes every turn of UQM's loops due by then, at
/// their own rates. The keys go to <see cref="Input"/>, one state of them for
/// every screen, as UQM has.
///
/// A side is the player's here, or the computer's. Guests' sides are item 8's:
/// a guest who says hello is refused with why.
///
/// It draws nothing: a view follows <see cref="Phase"/>, <see cref="Setup"/>,
/// <see cref="Pick"/> and <see cref="Battle"/>, attaching to the last two as
/// they're made (<see cref="BattleStarted"/>), hearing of each turn
/// (<see cref="Turned"/>), with <see cref="Black"/> over what they draw; the
/// client's sound gives it <see cref="SoundPlaying"/> and plays
/// <see cref="MusicScene"/> (item 7).
/// </summary>
public sealed class MeleeHost : IHosted
{
    /// <summary>A battle frame, and what the Godot layer advances by each physics frame: 24 a second, in ticks.</summary>
    public const int FrameTicks = MenuInput.OneSecond / 24;

    /// <summary>The fade to black before a battle and after it, with what UQM waits after it (StartMelee), in ticks.</summary>
    public const int FadeTime = MeleePickScreen.FadeTime;

    /// <summary>The fades themselves: half a second, in ticks.</summary>
    public const int FadeTicks = MenuInput.OneSecond / 2;

    /// <summary>How often UQM looks whether the sounds it waits for are over (WaitForSoundEnd), in ticks.</summary>
    public const int SoundSleep = MenuInput.OneSecond / 20;

    /// <summary>What UQM waits after a turn of the setup screen (30 a second), and of a save's problem over it (40), in ticks.</summary>
    public const int SetupSleep = MenuInput.OneSecond / 30, ProblemSleep = MenuInput.OneSecond / 40;

    /// <summary>The longest wait, once a pause is lifted, for the keys held to be let go (WaitForNoInput), in ticks.</summary>
    public const int ResumeTime = MenuInput.OneSecond / 4;

    /// <summary>How many of the last battles <see cref="Results"/> keeps.</summary>
    public const int MostResults = 20;

    /// <summary>What a guest who joins is told, until they can (stage 6d item 8).</summary>
    public const string NoGuests = "The host is playing Super Melee, which can't be joined yet.";

    private readonly BattleKit _kit;
    private readonly Func<uint> _seed;
    private readonly HostConnections _connections;
    private readonly List<MeleeResult> _results = new();
    private readonly List<MenuSound> _sounds = new();
    private IReadOnlyList<string> _problems = Array.Empty<string>();
    private long _time, _due;
    private long _resumeBy = -1;   // a pause lifted: its wait for the keys ends by then
    private bool _exitKey;         // F10 down (KEY_EXIT), on the setup screen or in a fade
    private bool _exitRequested;   // ExitRequested: "Really Quit?" at the setup screen's next turn
    private readonly MeleeSetup _opened;
    private MeleeSetup? _confirmed;   // what Battle! was confirmed with: the battle's, whatever is changed in the fade to it
    private uint _battleSeed;
    private int _frames;
    private bool _picked;             // a pick is under way: once it's made its sound is waited for
    private bool _soundWait;          // that wait (WaitForSoundEnd)
    private long _fadeFrom;           // the last fade's start
    private bool _fadeToBlack;

    /// <param name="setup">The setup screen, opened at time 0.</param>
    /// <param name="kit">The battles' ships and graphics.</param>
    /// <param name="seed">Each battle's seed; none: this machine's clock's.</param>
    public MeleeHost(MeleeSetupScreen setup, BattleKit kit, Func<uint>? seed = null)
    {
        Setup = setup;
        _opened = setup.Setup;
        _kit = kit;
        _seed = seed ?? (() => unchecked((uint)Environment.TickCount64));
        _connections = new HostConnections(this, text => Logged?.Invoke(text));
        _time = _due = _fadeFrom = setup.Now;
    }

    /// <summary>What happens, a line each, for the log.</summary>
    public event Action<string>? Logged;

    /// <summary>A battle has been made (<see cref="Battle"/>, <see cref="Pick"/>), before its first turn: a view attaches here.</summary>
    public event Action? BattleStarted;

    /// <summary>A turn is over: what it left stands until the next, of which one <see cref="Advance"/> can take several.</summary>
    public event Action? Turned;

    public MeleePhase Phase { get; private set; } = MeleePhase.Setup;

    /// <summary>The setup screen: the melee's setup too, all along.</summary>
    public MeleeSetupScreen Setup { get; }

    /// <summary>Whether the setup differs from the one the screen opened with: to be kept as Super Melee is left (WriteMeleeConfig).</summary>
    public bool SetupChanged => Setup.Setup != _opened;

    /// <summary>The battle's picks and game over, from its start until the setup screen opens again.</summary>
    public MeleePickScreen? Pick { get; private set; }

    /// <summary>The battle, from its start until the setup screen opens again.</summary>
    public MeleeBattle? Battle { get; private set; }

    /// <summary>The keys, for every screen: tell it of each as it goes down, comes up or is typed.</summary>
    public MenuInput Input => Setup.Input;

    /// <summary>The time, in ticks.</summary>
    public long Now => _time;

    /// <summary>
    /// How black the screen is now over what's drawn, 0 to 1 (FadeScreen, half
    /// a second each): the setup screen fades in as it opens, its turns
    /// already running, and out before the battle; the first picks' boxes in,
    /// the battle out. A pause doesn't hold a fade.
    /// </summary>
    public double Black
    {
        get
        {
            double gone = Math.Clamp((double)(_time - _fadeFrom) / FadeTicks, 0, 1);
            return _fadeToBlack ? gone : 1 - gone;
        }
    }

    private void Fade(bool toBlack) => (_fadeFrom, _fadeToBlack) = (_time, toBlack);

    /// <summary>
    /// Whether a sound still plays, for the waits UQM has for them to end
    /// (WaitForSoundEnd): any effect's (true: before a battle, its screen
    /// black), or the menus' channel's alone (false: a pick made, before the
    /// battle goes on). Asked at <see cref="SoundSleep"/>'s pace, so a turn's
    /// sounds must be playing by the time <see cref="Turned"/> is over. None:
    /// nothing is waited for.
    /// </summary>
    public Func<bool, bool>? SoundPlaying { get; set; }

    /// <summary>
    /// The melee's music (<see cref="Audio.MusicDirector.Show"/>): the setup
    /// screen's own (<c>music.meleemenu</c>, in no package), fading out with
    /// the screen; the battle's from the first picks made (BattleSong) until
    /// it's over, through the picks after them; else silence, its ditty
    /// playing on over the game over and the setup screen (differences.md
    /// row 126).
    /// </summary>
    public Audio.MusicScene MusicScene => Phase switch
    {
        MeleePhase.Setup => new Audio.MusicScene(Audio.MusicPlace.MeleeSetup, BattleKey),
        MeleePhase.ToBattle => new Audio.MusicScene(Audio.MusicPlace.MeleeSetupFading, BattleKey),
        MeleePhase.Battle when _frames > 0 && !Battle!.Over && Pick!.State != MeleePickState.Ended =>
            new Audio.MusicScene(Audio.MusicPlace.Battle, BattleKey),
        _ => Audio.MusicScene.Silence,
    };

    // The music's: another for each battle, and for the setup screen after it.
    private string BattleKey => Audio.MusicDirector.BattleKey(BattleNumber);

    /// <summary>Whether a battle is being fought: no pick to make, and the last one's sound heard to its end.</summary>
    public bool Fighting => Phase == MeleePhase.Battle && Pick!.State == MeleePickState.Battle && !_soundWait;

    /// <summary>The battle's number in this melee, from 1; on the setup screen the next one's.</summary>
    public int BattleNumber => BattlesOver + (Phase == MeleePhase.FromBattle ? 0 : 1);

    /// <summary>"Really Quit?", while it's up: over the setup screen, or the battle.</summary>
    public QuitConfirm? Quit => Phase == MeleePhase.Closed ? null : _setupQuit ?? Pick?.Quit;

    private QuitConfirm? _setupQuit;

    /// <summary>The last turn's menu sounds, in order (one channel: the last is heard).</summary>
    public IReadOnlyList<MenuSound> Sounds => _sounds;

    /// <summary>
    /// The battle as its last frame left it (<see cref="MeleeBattleView"/>),
    /// for the screen and the sounds: null before a battle's first frame and
    /// once it's over, its game over seen.
    /// </summary>
    public BattleSnapshot? Shown { get; private set; }

    /// <summary>What this computer hears of the melee, turn by turn: the menu sounds, the battle's frames', and its end (<see cref="Shown"/> gone).</summary>
    public HeardSounds Heard { get; } = new();

    private MeleeBattleView? _view;

    /// <summary>The last battles as they ended, the latest last (<see cref="MostResults"/> at most).</summary>
    public IReadOnlyList<MeleeResult> Results => _results;

    /// <summary>How many battles have ended.</summary>
    public int BattlesOver { get; private set; }

    /// <summary>The battle's seed and its frames so far (the last one's, once it's over).</summary>
    public (uint Seed, int Frames) BattleSoFar => (_battleSeed, _frames);

    /// <summary>
    /// Which of <see cref="Input"/>'s two sets of battle keys a side's player
    /// uses: the first, but for the top side's with a player at the bottom
    /// too, who has the second (UQM's templates; the second's keys are item 9's).
    /// </summary>
    public int KeySetOf(int side) =>
        side == MeleeBattle.Top && (Battle?.Sides[MeleeBattle.Bottom].Control ?? Setup.Setup.Bottom.Control) == MeleeControl.Human ? 1 : 0;

    // ------------------------------------------------------------ time

    /// <summary>Time goes on: every turn due by then, each at its own time.</summary>
    public void Advance(int ticks)
    {
        long until = _time + ticks;
        while (Phase != MeleePhase.Closed && !Paused && _due <= until)
        {
            _time = Math.Max(_time, _due);   // (one due in a pause: now, once, not as often as it was missed)
            Turn();
            foreach (var sound in _sounds)
                Heard.Menu(sound);
            Heard.Observe(Shown, MeleeBattleView.Viewer);
            Turned?.Invoke();
        }
        _time = until;
    }

    private void Turn()
    {
        _sounds.Clear();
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
                    _due = _time + SoundSleep;
                    break;
                }
                StartBattle();
                BattleTurn();
                break;
            case MeleePhase.Battle:
                BattleTurn();
                break;
            case MeleePhase.FromBattle:
                (Battle, Pick) = (null, null);
                Phase = MeleePhase.Setup;
                Fade(toBlack: false);
                Setup.BattleOver();
                SetupTurn();
                break;
        }
    }

    // ------------------------------------------------------------ the setup screen

    private void SetupTurn()
    {
        if (_setupQuit is { } quit)
        {   // DoConfirmExit
            Input.Update(_time);
            var answer = MeleePickScreen.AnswerQuit(quit, Input, _sounds);
            _due = _time + MeleePickScreen.ConfirmSleep;
            if (answer is not (QuitOutcome.Yes or QuitOutcome.No))
                return;
            _setupQuit = null;
            FlushInput();
            Input.SetDefaultRepeat(_time);
            if (answer is QuitOutcome.Yes)
                Close();
            return;   // UQM's turn goes on from here; the port's is the next
        }
        if (_exitRequested)
        {   // ConfirmExit
            _exitRequested = false;
            _setupQuit = new QuitConfirm(fromGameMenu: false);
            Input.SetDefaultRepeat(_time);
            FlushInput();
            return;   // its first turn's now
        }
        Setup.Step(_time);
        _exitRequested = _exitKey;
        _sounds.AddRange(Setup.Sounds);
        if (!ReferenceEquals(Setup.Problems, _problems))
        {
            _problems = Setup.Problems;
            foreach (string problem in _problems)
                Logged?.Invoke($"Melee teams: {problem}");
        }
        _due = _time + (Setup.State == MeleeSetupState.SaveProblem ? ProblemSleep : SetupSleep);
        if (Setup.State == MeleeSetupState.Battle)
        {
            Phase = MeleePhase.ToBattle;
            Fade(toBlack: true);
            _confirmed = Setup.Setup;
            _exitRequested = false;   // it's asked in the battle (F10 still down)
            _due = _time + FadeTime;
        }
        else if (Setup.State == MeleeSetupState.Closed)
            End();
    }

    private void FlushInput()
    {
        Input.Flush();
        _exitKey = false;
    }

    // ------------------------------------------------------------ the battle

    // StartMelee, its fade over.
    private void StartBattle()
    {
        _battleSeed = _seed();
        _frames = 0;
        Battle = MeleeBattle.Start(_confirmed!, _kit, _battleSeed);
        _view = new MeleeBattleView(Battle, BattleNumber);
        Pick = new MeleePickScreen(Battle, _time, input: Input) { KeySet = KeySetOf };
        if (_exitKey)
            Pick.AskQuit();
        _exitKey = false;
        _picked = _soundWait = false;
        Phase = MeleePhase.Battle;
        Fade(toBlack: false);
        var (top, bottom) = (Battle.Sides[MeleeBattle.Top], Battle.Sides[MeleeBattle.Bottom]);
        Logged?.Invoke($"Melee: \"{top.Team.Name}\" ({top.Control}, {top.StartingValue}) against \"{bottom.Team.Name}\" "
                       + $"({bottom.Control}, {bottom.StartingValue}), seed {_battleSeed}");
        BattleStarted?.Invoke();
    }

    // Battle: a turn of the picks' screen, and the frame it lets through. A pick made is heard to its end first
    // (GetMeleeStarShips' WaitForSoundEnd), the keys then read anew.
    private void BattleTurn()
    {
        var (battle, pick) = (Battle!, Pick!);
        if (_soundWait && SoundPlaying?.Invoke(false) == true)
        {
            _due = _time + SoundSleep;
            return;
        }
        _soundWait = false;
        if (pick.State == MeleePickState.Ended)
        {   // given up in a pick, its Yes heard to its end
            BattleEnds(battle, pick.Outcome);
            return;
        }
        _picked |= battle.Picking.Count > 0;
        pick.Step(_time);
        _sounds.AddRange(pick.Sounds);
        switch (pick.State)
        {
            case MeleePickState.Ended when _picked && pick.Outcome == MeleePickOutcome.GivenUp:
                _soundWait = true;   // GetMeleeStarShips waits whether a ship was picked or not
                _due = Math.Max(pick.Due, _time);
                break;
            case MeleePickState.Ended:
                BattleEnds(battle, pick.Outcome);
                break;
            case MeleePickState.Battle when _picked && battle.Picking.Count == 0:
                _picked = false;
                _soundWait = true;
                _due = Math.Max(pick.Due, _time);
                break;
            case MeleePickState.Battle when battle.Picking.Count == 0 && !battle.Over:
                battle.Step(side => battle.Sides[side].Control == MeleeControl.Human ? Input.BattleCurrent(KeySetOf(side)) : BattleInput.None);
                ++_frames;
                Shown = _view!.Snapshot();
                _due = pick.Due + FrameTicks;
                break;
            case MeleePickState.Over or MeleePickState.Battle:
                _due = Math.Max(pick.Due, _time + MeleePickScreen.PickSleep);
                break;
            default:
                _due = pick.Due;
                break;
        }
    }

    private void BattleEnds(MeleeBattle battle, MeleePickOutcome outcome)
    {
        var winner = battle.Winner;   // before the ships are freed: one given up has none
        battle.Battle.UninitShips();
        Shown = null;
        var result = new MeleeResult(_battleSeed, _frames, outcome, winner?.Number, battle.Sides.Select(s => new MeleeSideResult(
            s.Control, s.Team.Name, s.StartingValue, s.Value, s.Fleet.Where(f => !f.CrossedOut).Select(f => f.Kind).ToArray(),
            s.Fleet.Where(f => f.CrossedOut).Select(f => f.Kind).ToArray())).ToArray());
        ++BattlesOver;
        _results.Add(result);
        if (_results.Count > MostResults)
            _results.RemoveAt(0);
        Logged?.Invoke($"Melee: {Words(result)} after {_frames} frames");
        if (outcome == MeleePickOutcome.Quit)
        {
            Close();
            return;
        }
        Phase = MeleePhase.FromBattle;
        Fade(toBlack: true);
        _due = _time + FadeTime;
    }

    private static string Words(MeleeResult result) =>
        result.Outcome == MeleePickOutcome.GivenUp ? "given up"
        : result.Winner is not int side ? "a draw"
        : $"\"{result.Sides[side].Team}\" ({(side == MeleeBattle.Top ? "top" : "bottom")}) wins, {result.Sides[side].Value} of {result.Sides[side].StartingValue} left";

    // ------------------------------------------------------------ leaving

    /// <summary>
    /// F10 (KEY_EXIT): "Really Quit?" at the turn after next, unless it's up.
    /// On the setup screen its Yes leaves Super Melee, as at a game over;
    /// in a pick or the battle it gives the battle up; pressed in a fade it's
    /// asked once that's over. Not heard in a pause.
    /// </summary>
    public void AskQuit()
    {
        if (Paused || _setupQuit is not null)
            return;
        if (Phase == MeleePhase.Battle)
            Pick!.AskQuit();
        else if (Phase != MeleePhase.Closed)
            _exitKey = true;
    }

    /// <summary>Super Melee is left, from outside too (the window closed): what was half done on the setup screen given up, <see cref="MeleeSetupScreen.Setup"/> standing to be kept.</summary>
    public void Close()
    {
        if (Phase == MeleePhase.Closed)
            return;
        Setup.Close();
        End();
    }

    private void End()
    {
        Phase = MeleePhase.Closed;
        Shown = null;
        Paused = false;
        _setupQuit = null;
        Logged?.Invoke("Melee: left");
    }

    // ------------------------------------------------------------ the pause

    /// <summary>The host has it paused: no turn is taken, though the time goes on (UQM's clock does: a game over's 4 s, the computer's half second).</summary>
    public bool Paused { get; private set; }

    /// <summary>
    /// The pause key: the pause, or its end. UQM's setup screen, the fades
    /// round a battle and "Really Quit?" can't be paused: false, nothing changed. As it ends the keys
    /// held are waited for to be let go, for a quarter of a second at most,
    /// then forgotten.
    /// </summary>
    public bool TogglePause()
    {
        if (Paused)
        {
            Paused = false;
            _resumeBy = _time + ResumeTime;
            return true;
        }
        if (_resumeBy >= 0 || Phase != MeleePhase.Battle || Quit is not null)
            return false;
        return Paused = true;
    }

    // A turn of WaitForNoInput, then the keys flushed (F10 pressed before the pause or in this wait is still asked): whether it's over, the game going on.
    private bool Resumed()
    {
        Input.Update(_time);
        if (Input.AnyCurrent && _time < _resumeBy)
        {
            _due = _time + MenuInput.OneSecond / 40;
            return false;
        }
        _resumeBy = -1;
        Input.Flush();
        return true;
    }

    // ------------------------------------------------------------ the connections

    public int Version { get; set; } = Protocol.Version;

    /// <summary><see cref="HostConnections.Clock"/>.</summary>
    public Func<double> Clock
    {
        get => _connections.Clock;
        set => _connections.Clock = value;
    }

    public void Connected(long peer) => _connections.Await(peer);

    /// <summary>A guest says hello: refused, for its version as a story game's host does, or for want of item 8. Null for a packet that isn't a hello.</summary>
    public Protocol.Welcome? Hello(long peer, byte[] packet)
    {
        if (Protocol.HandshakeVersion(packet) is int version)
        {
            if (version != Version)
                return _connections.RefuseVersion(peer, version, 0, 0);
            if (_connections.TryReadHello(packet) is { PlayerId: not null, Name: not null } hello)
            {
                if (_connections.RefusePlayer(peer, hello.PlayerId, hello.Name, 0, 0) is { } refused)
                    return refused;
                Logged?.Invoke($"{hello.Name} ({hello.PlayerId}): refused, a melee can't be joined yet");
                return new Protocol.Welcome(JoinResult.Full, "", 0, NoGuests);
            }
        }
        _connections.NotAHello(peer);
        return null;
    }

    public bool InGame(long peer) => _connections.Players.ContainsKey(peer);

    public void GuestLeft(long peer)
    {
        _connections.Players.Remove(peer);
        _connections.Forget(peer);
    }

    public void HeldUp(double seconds) => _connections.HeldUp(seconds);

    public IReadOnlyList<long> TakePeersToDrop() => _connections.TakePeersToDrop();
}
