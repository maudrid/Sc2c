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
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Melee;

/// <summary>Where a melee is (<see cref="MeleeSession"/>).</summary>
public enum MeleePhase
{
    /// <summary>The setup screen (<see cref="MeleeSession.Setup"/>), or "Really Quit?" over it.</summary>
    Setup,
    /// <summary>It fades to black, the battle about to start.</summary>
    ToBattle,
    /// <summary>The battle with its picks and its game over (<see cref="MeleeSession.Pick"/>).</summary>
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
/// <param name="Seed">What everything random in it came from (0 on a guest's computer: the host's to know).</param>
/// <param name="Frames">How many frames it lasted (a guest: the last it was sent).</param>
/// <param name="Outcome">How it ended.</param>
/// <param name="Winner">The side's number (<see cref="MeleeBattle.Bottom"/>, <see cref="MeleeBattle.Top"/>), or null: neither has a ship left, or it was given up.</param>
/// <param name="Sides">Both sides, by their numbers.</param>
public sealed record MeleeResult(uint Seed, int Frames, MeleePickOutcome Outcome, int? Winner, IReadOnlyList<MeleeSideResult> Sides);

/// <summary>
/// Super Melee as one computer runs and shows it (stage 6d items 6 and 8):
/// the setup screen, its battle with the picks and the game over, and back
/// to the setup screen, until it's quit. <see cref="MeleeHost"/> is the
/// host's, <see cref="MeleeGuest"/> a guest's, which follows the host's. It
/// owns the time: <see cref="Advance"/> takes every turn of UQM's loops due by
/// then, at their own rates. The keys go to <see cref="Input"/>, one state of
/// them for every screen, as UQM has.
///
/// It draws nothing: a view follows <see cref="Phase"/>, <see cref="Setup"/>,
/// <see cref="Pick"/> and <see cref="Shown"/>, attaching to the picks as
/// they're made (<see cref="BattleStarted"/>), hearing of each turn
/// (<see cref="Turned"/>), with <see cref="Black"/> over what they draw and
/// <see cref="Line"/> beside it; the client's sound gives it
/// <see cref="SoundPlaying"/> and plays <see cref="MusicScene"/>.
/// </summary>
public abstract class MeleeSession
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

    /// <summary>
    /// The battle frames between a guest's keys and the host's use of them,
    /// counted from the last frame the guest had: a story game's
    /// (<see cref="GameSettings.InputDelayFrames"/>). The host's own keys act at once.
    /// </summary>
    public const int InputDelayFrames = 2;

    /// <summary>How many of the last battles <see cref="Results"/> keeps.</summary>
    public const int MostResults = 20;

    private readonly List<MeleeResult> _results = new();
    private readonly List<MenuSound> _sounds = new();
    private readonly List<(string Text, long Until)> _notices = new();
    private IReadOnlyList<string> _problems = Array.Empty<string>();
    private bool _exitKey;         // F10 down (KEY_EXIT), on the setup screen or in a fade
    private bool _exitRequested;   // ExitRequested: "Really Quit?" at the setup screen's next turn
    private QuitConfirm? _setupQuit;
    private long _fadeFrom;        // the last fade's start
    private bool _fadeToBlack;
    private string? _said;         // on the setup screen's line, until a key

    /// <param name="setup">The setup screen, opened at time 0.</param>
    protected MeleeSession(MeleeSetupScreen setup)
    {
        Setup = setup;
        Now = Due = _fadeFrom = setup.Now;
    }

    /// <summary>What happens, a line each, for the log.</summary>
    public event Action<string>? Logged;

    /// <summary>A battle has been made (<see cref="Pick"/>), before its first turn: a view attaches here.</summary>
    public event Action? BattleStarted;

    /// <summary>A turn is over: what it left stands until the next, of which one <see cref="Advance"/> can take several.</summary>
    public event Action? Turned;

    protected void Log(string text) => Logged?.Invoke(text);

    protected void TellBattleStarted() => BattleStarted?.Invoke();

    public MeleePhase Phase { get; protected set; } = MeleePhase.Setup;

    /// <summary>Whether it's shown yet: a guest's isn't until the host has said how it stands.</summary>
    public virtual bool Open => true;

    /// <summary>The setup screen: the melee's setup too, all along.</summary>
    public MeleeSetupScreen Setup { get; }

    /// <summary>The setup to be kept as Super Melee is left (WriteMeleeConfig).</summary>
    public abstract MeleeSetup Kept { get; }

    /// <summary>Whether it differs from the one this player had: to be written.</summary>
    public abstract bool SetupChanged { get; }

    /// <summary>The battle's picks and game over, from its start until the setup screen opens again.</summary>
    public MeleePickScreen? Pick { get; protected set; }

    /// <summary>The keys, for every screen: tell it of each as it goes down, comes up or is typed.</summary>
    public MenuInput Input => Setup.Input;

    /// <summary>The time, in ticks.</summary>
    public long Now { get; private set; }

    /// <summary>When the next turn is due.</summary>
    protected long Due { get; set; }

    /// <summary>
    /// How black the screen is now over what's drawn, 0 to 1 (FadeScreen, half
    /// a second each): the setup screen fades in as it opens, its turns
    /// already running, and out before the battle; the first picks' boxes in,
    /// the battle out. A pause doesn't hold a fade.
    /// </summary>
    public virtual double Black
    {
        get
        {
            double gone = Math.Clamp((double)(Now - _fadeFrom) / FadeTicks, 0, 1);
            return _fadeToBlack ? gone : 1 - gone;
        }
    }

    protected void Fade(bool toBlack) => (_fadeFrom, _fadeToBlack) = (Now, toBlack);

    /// <summary>
    /// Whether a sound still plays, for the waits UQM has for them to end
    /// (WaitForSoundEnd): any effect's (true: before a battle, its screen
    /// black), or the menus' channel's alone (false: a pick made, before the
    /// battle goes on). Asked at <see cref="SoundSleep"/>'s pace, so a turn's
    /// sounds must be playing by the time <see cref="Turned"/> is over. None:
    /// nothing is waited for. A guest's melee waits for the host's alone.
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
        MeleePhase.Battle when BattleSoFar.Frames > 0 && !BattleOver && Pick!.State != MeleePickState.Ended =>
            new Audio.MusicScene(Audio.MusicPlace.Battle, BattleKey),
        _ => Audio.MusicScene.Silence,
    };

    // The music's: another for each battle, and for the setup screen after it.
    private string BattleKey => Audio.MusicDirector.BattleKey(BattleNumber);

    /// <summary>Whether the battle on is over, its game over up or about to be.</summary>
    protected abstract bool BattleOver { get; }

    /// <summary>Whether a battle is being fought: no pick to make, and the last one's sound heard to its end.</summary>
    public abstract bool Fighting { get; }

    /// <summary>The battle's number in this melee, from 1; on the setup screen the next one's.</summary>
    public abstract int BattleNumber { get; }

    /// <summary>"Really Quit?", while it's up: over the setup screen, or the battle.</summary>
    public QuitConfirm? Quit => Phase == MeleePhase.Closed ? null : _setupQuit ?? Pick?.Quit;

    /// <summary>The last turn's menu sounds, in order (one channel: the last is heard).</summary>
    public IReadOnlyList<MenuSound> Sounds => _sounds;

    protected void AddSounds(IEnumerable<MenuSound> sounds) => _sounds.AddRange(sounds);

    /// <summary>
    /// The battle as its last frame left it (<see cref="MeleeBattleView"/>),
    /// for the screen and the sounds: null before a battle's first frame and
    /// once it's over, its game over seen.
    /// </summary>
    public BattleSnapshot? Shown { get; protected set; }

    /// <summary>What this computer hears of the melee, turn by turn: the menu sounds, the battle's frames', and its end (<see cref="Shown"/> gone).</summary>
    public HeardSounds Heard { get; } = new();

    /// <summary>The last battles as they ended, the latest last (<see cref="MostResults"/> at most).</summary>
    public IReadOnlyList<MeleeResult> Results => _results;

    /// <summary>How many battles have ended here.</summary>
    public int BattlesOver { get; private set; }

    /// <summary>The battle's seed (0 on a guest's computer) and its frames so far (the last one's, once it's over).</summary>
    public abstract (uint Seed, int Frames) BattleSoFar { get; }

    /// <summary>A battle over, as its picks have it.</summary>
    protected MeleeResult AddResult(IMeleePicks battle, MeleePickOutcome outcome, int? winner, Func<int, MeleeControl> control)
    {
        var sides = new[] { MeleeBattle.Bottom, MeleeBattle.Top }.Select(side =>
        {
            var team = battle.Team(side);
            var slots = Enumerable.Range(0, MeleeTeam.Slots).Where(slot => team[slot] != MeleeShip.None).ToLookup(slot => battle.CrossedOut(side, slot), slot => team[slot]);
            return new MeleeSideResult(control(side), team.Name, battle.StartingValue(side), battle.Value(side), slots[false].ToArray(), slots[true].ToArray());
        }).ToArray();
        var result = new MeleeResult(BattleSoFar.Seed, BattleSoFar.Frames, outcome, winner, sides);
        ++BattlesOver;
        _results.Add(result);
        if (_results.Count > MostResults)
            _results.RemoveAt(0);
        Log($"Melee: {Words(result)} after {result.Frames} frames");
        return result;
    }

    private static string Words(MeleeResult result) =>
        result.Outcome == MeleePickOutcome.GivenUp ? "given up"
        : result.Winner is not int side ? "a draw"
        : $"\"{result.Sides[side].Team}\" ({(side == MeleeBattle.Top ? "top" : "bottom")}) wins, {result.Sides[side].Value} of {result.Sides[side].StartingValue} left";

    /// <summary>
    /// Which of <see cref="Input"/>'s two sets of battle keys a side's player
    /// here uses (<see cref="FlightKeys"/>): the first, but for the top side's with the bottom
    /// this computer's too: a second player's at the same keyboard, who has the second (stage 6d item 9).
    /// </summary>
    public int KeySetOf(int side) => side == MeleeBattle.Top && Table.Bottom.Has(You) ? 1 : 0;

    // ------------------------------------------------------------ time

    /// <summary>Time goes on: every turn due by then, each at its own time.</summary>
    public void Advance(int ticks)
    {
        long until = Now + ticks;
        BeforeTurns();
        while (Phase != MeleePhase.Closed && !Paused && Due <= until)
        {
            Now = Math.Max(Now, Due);   // (one due in a pause: now, once, not as often as it was missed)
            _sounds.Clear();
            Turn();
            foreach (var sound in _sounds)
                Heard.Menu(sound);
            Heard.Observe(Shown, MeleeBattleView.Viewer);
            Turned?.Invoke();
        }
        Now = until;
    }

    /// <summary>What's done once each <see cref="Advance"/>, before its turns, in a pause too.</summary>
    protected virtual void BeforeTurns()
    {
    }

    /// <summary>A turn of the loop it's in.</summary>
    protected abstract void Turn();

    // ------------------------------------------------------------ the setup screen

    /// <summary>A turn of the setup screen, or of "Really Quit?" over it.</summary>
    protected void SetupTurn()
    {
        if (_setupQuit is { } quit)
        {   // DoConfirmExit
            Input.Update(Now);
            var answer = MeleePickScreen.AnswerQuit(quit, Input, _sounds);
            Due = Now + MeleePickScreen.ConfirmSleep;
            if (answer is not (QuitOutcome.Yes or QuitOutcome.No))
                return;
            _setupQuit = null;
            FlushInput();
            Input.SetDefaultRepeat(Now);
            if (answer is QuitOutcome.Yes)
                Close();
            return;   // UQM's turn goes on from here; the port's is the next
        }
        if (_exitRequested)
        {   // ConfirmExit
            _exitRequested = false;
            _setupQuit = new QuitConfirm(fromGameMenu: false);
            Input.SetDefaultRepeat(Now);
            FlushInput();
            return;   // its first turn's now
        }
        bool confirming = Setup.State == MeleeSetupState.Confirm;
        Setup.Step(Now);
        _exitRequested = _exitKey;
        _sounds.AddRange(Setup.Sounds);
        if (!ReferenceEquals(Setup.Problems, _problems))
        {
            _problems = Setup.Problems;
            foreach (string problem in _problems)
                Log($"Melee teams: {problem}");
        }
        Due = Now + (Setup.State == MeleeSetupState.SaveProblem ? ProblemSleep : SetupSleep);
        if (Setup.State == MeleeSetupState.Closed)
        {
            End();
            return;
        }
        if (Input.Pulsed != MenuKeys.None)
            _said = null;
        if (confirming && Setup.State == MeleeSetupState.Menu && Input.IsPulsed(MenuKeys.Cancel) && Hosted)
            _said = Cancelled;
        SetupStepped();
        Setup.Status = SetupLine;
    }

    /// <summary>What a turn of the setup screen did is followed: its changes, its confirmation, the battle's start.</summary>
    protected abstract void SetupStepped();

    /// <summary>The setup screen is left for a battle: what's half done on it is given up, and it fades to black.</summary>
    protected void ToBattle()
    {
        Setup.Begin();
        _setupQuit = null;       // (one up as the others' battle starts)
        _exitRequested = false;  // it's asked in the battle (F10 still down)
        _said = null;            // (it was of the setup before the battle)
        Phase = MeleePhase.ToBattle;
        Fade(toBlack: true);
        Due = Now + FadeTime;
    }

    /// <summary>A battle has faded to black: the setup screen opens again.</summary>
    protected void BackToSetup()
    {
        Pick = null;
        Phase = MeleePhase.Setup;
        Fade(toBlack: false);
        Setup.BattleOver();
        SetupTurn();
    }

    /// <summary>F10 pressed in the fade is asked in the battle's first turn.</summary>
    protected void AskAsItStarts()
    {
        if (_exitKey)
            Pick!.AskQuit();
        _exitKey = false;
    }

    private void FlushInput()
    {
        Input.Flush();
        _exitKey = false;
    }

    // ------------------------------------------------------------ the players

    /// <summary>The players and their sides, as they stand.</summary>
    public abstract MeleeTable Table { get; }

    /// <summary>This computer's player's number in it.</summary>
    public abstract int You { get; }

    /// <summary>Whose turn it is on a side of the battle, or null: the computer's.</summary>
    protected abstract int? PlayerOf(int side);

    /// <summary>Whether anyone is in the melee but its host: with nobody else, nothing is said of players.</summary>
    public bool Hosted => Table.Players.Count > 1;

    /// <summary>The setup screen's line after a confirmation taken back by the player's own Cancel (UQM's words, but for its button).</summary>
    public const string Cancelled = "Confirmation cancelled. Choose Battle! to confirm again.";

    /// <summary>What's said to the last to confirm until the host has begun the battle.</summary>
    public const string EveryoneReady = "Everyone is ready for the battle.";

    /// <summary>What's said to a player who chooses Battle! or changes a team without a side.</summary>
    public const string Watching = "You're watching. Choose a side's control to play it.";

    /// <summary>What's said to a player who changes the other side's team.</summary>
    public const string NotYours = "That side's team is its own players' to change.";

    /// <summary>Something said on the setup screen's line, until a key.</summary>
    protected void Say(string? text) => _said = text;

    /// <summary>A confirmation taken back because someone else changed something (UQM's "changed something -- need to reconfirm").</summary>
    protected void SayChanged(int by) =>
        Say($"{(by == You ? "Something was changed." : Table.Player(by) is { } p ? $"{p.Shown} changed something." : "A player has left.")} Choose Battle! to confirm again.");

    // The setup screen's line (UQM's status message): who is waited for, and who waits.
    private string SetupLine
    {
        get
        {
            if (!Hosted)
                return "";
            if (Setup.State == MeleeSetupState.Confirm)
                return Table.WaitedFor(You) is { Count: > 0 } waited ? $"Waiting for {Table.NamesOf(waited)} to confirm." : EveryoneReady;
            if (_said is not null)
                return _said;
            var ready = Table.Confirmed.Where(p => p != You).ToArray();
            return ready.Length == 0 ? "" : $"{Table.NamesOf(ready)} {(ready.Length == 1 ? "is" : "are")} ready for the battle.";
        }
    }

    /// <summary>
    /// The line beside the screen while the melee has guests: the last thing
    /// said to everyone, for a while, or else who has each side. Null for none.
    /// Only the newest thing said while there's one row for it (<see cref="OneRow"/>).
    /// </summary>
    public string? Line
    {
        get
        {
            var said = _notices.Where(n => Now < n.Until).Select(n => n.Text).ToArray();
            return said.Length > 0 ? OneRow ? said[^1] : string.Join("\n", said) : Hosted && Phase != MeleePhase.Closed ? SidesLine : null;
        }
    }

    /// <summary>
    /// Whether the setup screen's own message is up (<see cref="MeleeSetupScreen.Status"/>), its two rows leaving the
    /// line one below them; all through the fade to the battle, the last message staying on the picture.
    /// </summary>
    public bool OneRow => Phase == MeleePhase.ToBattle || Phase == MeleePhase.Setup && Setup.Status.Length > 0;

    // Who has the sides, and who watches; in a battle whose turn it is.
    private string SidesLine
    {
        get
        {
            var table = Table;
            if (Phase == MeleePhase.Battle && Pick is { } pick)
            {
                string Turn(int side) => $"{(side == MeleeBattle.Top ? "Top" : "Bottom")}: "
                    + (PlayerOf(side) is int p ? table.NameOn(MeleeTable.PlaceOf(side), p) : "the computer") + (pick.CursorOf(side) is { Done: false } ? " picks" : "");
                return $"{Turn(MeleeBattle.Top)}    {Turn(MeleeBattle.Bottom)}";
            }
            string Side(MeleePlace place) => table[place] is { Players.Count: 0 } s ? MeleeTable.ComputerWords(s.Computer) : table.NamesOn(place);
            var watching = table.Players.Where(p => !table.Plays(p.Number)).Select(p => p.Number).ToArray();
            return $"Top: {Side(MeleePlace.Top)}    Bottom: {Side(MeleePlace.Bottom)}" + (watching.Length > 0 ? $"    Watching: {table.NamesOf(watching)}" : "");
        }
    }

    /// <summary>Something for this player to read beside the screen, for a while, and for the log.</summary>
    public void Notify(string text, double seconds = PlayerSession.NoticeSeconds)
    {
        _notices.RemoveAll(n => Now >= n.Until);
        if (_notices.Count >= 3)
            _notices.RemoveAt(0);
        _notices.Add((text, Now + (long)(seconds * MenuInput.OneSecond)));
        Log(text);
    }

    /// <summary>Something said that isn't so any more, taken away.</summary>
    protected void Unsay(string text) => _notices.RemoveAll(n => n.Text == text);

    // ------------------------------------------------------------ leaving

    /// <summary>
    /// F10 (KEY_EXIT): "Really Quit?" at the turn after next, unless it's up.
    /// On the setup screen its Yes leaves Super Melee, as at a game over;
    /// in a pick or the battle it gives the battle up (a guest who only
    /// watches it leaves); pressed in a fade it's asked once that's over. Not
    /// heard in the host's own pause.
    /// </summary>
    public virtual void AskQuit()
    {
        if (Paused || _setupQuit is not null)
            return;
        if (Phase == MeleePhase.Battle)
            Pick!.AskQuit();
        else if (Phase != MeleePhase.Closed)
            _exitKey = true;
    }

    /// <summary>Super Melee is left, from outside too (the window closed): what was half done on the setup screen given up, <see cref="Kept"/> standing to be kept.</summary>
    public void Close()
    {
        if (Phase == MeleePhase.Closed)
            return;
        Setup.Close();
        End();
    }

    protected void End()
    {
        Phase = MeleePhase.Closed;
        Shown = null;
        Paused = false;
        _setupQuit = null;
        Log("Melee: left");
    }

    // ------------------------------------------------------------ the pause

    /// <summary>The host has it paused: no turn is taken, though the time goes on (UQM's clock does: a game over's 4 s, the computer's half second).</summary>
    public bool Paused { get; protected set; }

    /// <summary>The pause key: the pause, or its end. False, nothing changed, where there's none: only the host pauses (question 46).</summary>
    public virtual bool TogglePause() => false;
}
