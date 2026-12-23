// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/melee.c
// DoMelee, DoEdit, DoConfirmSettings, MeleeOptionSelect; buildpick.c
// DoPickShip; loadmele.c DoLoadTeam, DoSaveTeam; src/uqm/util.c
// WaitForAnyButton), Copyright Paul Reiche, Fred Ford and Toys for Bob,
// Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Session;
using Crateris.Core.World;

namespace Crateris.Core.Melee;

/// <summary>The setup screen's menu, down the screen's right side (MELEE_OPTIONS, without the network's "Net..." pair).</summary>
public enum MeleeOption
{
    ControlsTop,
    SaveTop,
    LoadTop,
    Battle,
    LoadBottom,
    SaveBottom,
    ControlsBottom,
    Quit,
}

/// <summary>What the setup screen is doing (UQM's InputFunc, and the loops it runs in one).</summary>
public enum MeleeSetupState
{
    /// <summary>The menu: <see cref="MeleeSetupScreen.Option"/> (DoMelee).</summary>
    Menu,
    /// <summary>The fleets' grid: <see cref="MeleeSetupScreen.Side"/>, <see cref="MeleeSetupScreen.Row"/> and <see cref="MeleeSetupScreen.Column"/> (DoEdit).</summary>
    Grid,
    /// <summary>The team's name in the grid being typed: <see cref="MeleeSetupScreen.NameEntry"/> (DoTextEntry).</summary>
    Name,
    /// <summary>A ship being picked for the grid's slot: <see cref="MeleeSetupScreen.PickShip"/> (DoPickShip).</summary>
    Pick,
    /// <summary>A team being picked for <see cref="MeleeSetupScreen.Side"/> from <see cref="MeleeSetupScreen.LoadTeams"/> (DoLoadTeam).</summary>
    Load,
    /// <summary>A team wasn't saved: SaveProblem's box, until a key pressed after those held are let go.</summary>
    SaveProblem,
    /// <summary>Battle! was taken: the battle starts at the next turn, unless a key or a change from elsewhere takes it back (DoConfirmSettings).</summary>
    Confirm,
    /// <summary>The battle is on, or about to be, with <see cref="MeleeSetupScreen.Setup"/>: the screen waits for <see cref="MeleeSetupScreen.BattleOver"/>.</summary>
    Battle,
    /// <summary>Quit, or <see cref="MeleeSetupScreen.Close"/>.</summary>
    Closed,
}

/// <summary>What the ship's panel shows (DrawMeleeShipStrings).</summary>
public enum MeleePanelKind
{
    /// <summary>The screen's own picture there: nothing shown since it opened, or since a battle.</summary>
    Blank,
    /// <summary>"Empty Slot".</summary>
    EmptySlot,
    /// <summary>"Team Name".</summary>
    TeamName,
    /// <summary>A ship: its picture, race, class and cost.</summary>
    Ship,
}

/// <summary>The ship's panel: <paramref name="Ship"/> is the one shown, if it's a ship's.</summary>
public readonly record struct MeleePanel(MeleePanelKind Kind, MeleeShip Ship)
{
    public static readonly MeleePanel Blank = new(MeleePanelKind.Blank, MeleeShip.None), TeamName = new(MeleePanelKind.TeamName, MeleeShip.None);

    /// <summary>A slot's: its ship, or "Empty Slot".</summary>
    public static MeleePanel Of(MeleeShip ship) => new(ship == MeleeShip.None ? MeleePanelKind.EmptySlot : MeleePanelKind.Ship, ship);
}

/// <summary>
/// What UQM's setup screen draws, asked for as a turn goes (<see cref="MeleeSetupScreen.Drawing"/>),
/// where UQM's code draws it: how it looks is the view's, from the screen's
/// properties as they stand at that moment.
/// </summary>
public enum MeleeDraw
{
    /// <summary>A turn that takes changes from elsewhere begins (netInput's place): those not drawn yet are.</summary>
    Turn,
    /// <summary>The whole screen, afresh (InitMelee).</summary>
    Screen,
    /// <summary>What the cursor is on, unlit (Deselect): the pick's ship, the grid's slot or name, or the menu's entry.</summary>
    Unlit,
    /// <summary>The same, lit (Select).</summary>
    Lit,
    /// <summary>The same, flashing: lit or unlit in turn as the time comes (Melee_flashSelection).</summary>
    Flash,
    /// <summary>The ship's panel (DrawMeleeShipStrings).</summary>
    Panel,
    /// <summary>The setup changed here (Melee_LocalChange_*, nextControlType).</summary>
    Setup,
    /// <summary>The name being typed, <see cref="MeleeSetupScreen.NameEntry"/> (DrawTeamString's editing state).</summary>
    Name,
    /// <summary>The name's typing over with nothing changed: the name as it was.</summary>
    NameLeft,
    /// <summary>The ship pick, over the fleets (DrawPickFrame).</summary>
    Pick,
    /// <summary>What was under the pick.</summary>
    PickLeft,
    /// <summary>Load's list, its teams in view (DrawFileStrings).</summary>
    Teams,
    /// <summary>The list's team the cursor is on, unlit (SelectFileString).</summary>
    TeamUnlit,
    /// <summary>The same, lit.</summary>
    TeamLit,
    /// <summary>The same, flashing (flashSelectedTeam).</summary>
    TeamFlash,
    /// <summary>What was under Load's list.</summary>
    TeamsLeft,
    /// <summary>"Saving . . ." (ConfirmSaveLoad), until the next <see cref="Turn"/> or <see cref="SaveProblem"/>.</summary>
    Saving,
    /// <summary>The box of a team that wasn't saved (SaveProblem), until <see cref="SaveProblemLeft"/>.</summary>
    SaveProblem,
    /// <summary>What was under that box.</summary>
    SaveProblemLeft,
}

/// <summary>
/// Super Melee's setup screen without its drawing (Melee): the menu, the
/// two fleets' grid, the ship pick, a team's name typed, Load's list and
/// Save. Driven by keys (<see cref="Input"/>'s <see cref="MenuInput.KeyDown"/>,
/// <see cref="MenuInput.KeyUp"/> and <see cref="MenuInput.Type"/> as they
/// come) and <see cref="Step"/>, a turn of UQM's loop: UQM's runs 30 a
/// second, and as there the keys that pulse in a turn act together. The view
/// draws what <see cref="Drawing"/> asks for as a turn goes, and plays
/// <see cref="Sounds"/>; when what flashes does is its own.
///
/// Every change to the setup is a <see cref="MeleeEdit"/>, made in one place
/// (<see cref="Change"/>) and listed in <see cref="Edits"/>; one from
/// elsewhere comes in by <see cref="Apply"/>.
/// </summary>
public sealed class MeleeSetupScreen
{
    /// <summary>NUM_MELEE_ROWS and NUM_MELEE_COLUMNS: a fleet's slots in the grid. Row <see cref="Rows"/> is the team's name.</summary>
    public const int Rows = 2, Columns = 7;

    /// <summary>NUM_PICK_ROWS and NUM_PICK_COLS: the ship pick's.</summary>
    public const int PickRows = 5, PickColumns = 5;

    /// <summary>LOAD_TEAM_VIEW_SIZE: Load's list shows this many teams.</summary>
    public const int LoadViewSize = 5;

    /// <summary>With the computer on both sides, the battle starts when the menu's cursor hasn't moved for longer than this (ticks).</summary>
    public const int AttractDelay = 10 * MenuInput.OneSecond;

    /// <summary>MELEE_BOX_WIDTH's 7 columns less 29: a name is drawn in this much, two pixels of it the text's edge (DrawTeamString).</summary>
    public const int NameWidth = 7 * 35 - 29;

    private readonly IReadOnlyList<MeleeTeam> _prebuilt;
    private readonly TeamFiles? _files;
    private readonly JoystickAlphabet? _joystick;
    private readonly Func<string, int>? _nameWidth;
    private readonly List<MenuSound> _sounds = new();
    private readonly List<MeleeEdit> _edits = new();
    private IReadOnlyList<TeamFile> _saved = Array.Empty<TeamFile>();
    private List<string> _problems = new();
    private long _lastInput;       // LastInputTime
    private bool _opening = true;  // DoMelee's !Initialized
    private bool _awaitRelease;    // SaveProblem's WaitForNoInput, before its wait for a key
    private bool _closing;         // Close at work: nothing drawn
    private string? _savedAs;      // the file a save that failed was for

    /// <param name="setup">The setup to open with: the last one kept, or <see cref="MeleeSetup.Default"/>.</param>
    /// <param name="prebuilt">Load's first teams (<see cref="PrebuiltTeams.All"/>).</param>
    /// <param name="files">The player's own teams, listed after them and saved to (none: every save fails).</param>
    /// <param name="joystick">The joystick alphabet, for a name.</param>
    /// <param name="nameWidth">A name's width on the screen (the micro font's TextRect); none: every name fits.</param>
    /// <param name="now">The time, in ticks (<see cref="MenuInput.OneSecond"/> a second), as <see cref="Step"/>'s.</param>
    public MeleeSetupScreen(MeleeSetup setup, IReadOnlyList<MeleeTeam> prebuilt, TeamFiles? files, JoystickAlphabet? joystick,
        Func<string, int>? nameWidth, long now)
    {
        if (prebuilt.Count == 0)
            throw new ArgumentException("Load's list is never empty", nameof(prebuilt));
        Setup = setup;
        _prebuilt = prebuilt;
        _files = files;
        _joystick = joystick;
        _nameWidth = nameWidth;
        LoadTeams = prebuilt;
        ListTeams();
        Input.SetDefaultRepeat(now);
        Input.SetMenuSounds(MenuPair.Menu);
        Input.Flush();
        Now = _lastInput = now;
    }

    /// <summary>The keys: tell it of each as it goes down, comes up or is typed.</summary>
    public MenuInput Input { get; } = new();

    public MeleeSetupState State { get; private set; }

    /// <summary>
    /// Called for each of the things UQM draws in a <see cref="Step"/>, in
    /// its order, as the properties stand when UQM draws it. A change from
    /// elsewhere is drawn at the next <see cref="MeleeDraw.Turn"/>. <see cref="Close"/>
    /// draws nothing: the screen goes.
    /// </summary>
    public Action<MeleeDraw>? Drawing { get; set; }

    /// <summary>The last turn's time (GetTimeCounter), for what flashes.</summary>
    public long Now { get; private set; }

    /// <summary>The two sides as they stand: to be kept as the screen closes (WriteMeleeConfig), and the battle's.</summary>
    public MeleeSetup Setup { get; private set; }

    /// <summary>The menu's entry chosen, lit in <see cref="MeleeSetupState.Menu"/> and <see cref="MeleeSetupState.Confirm"/> (in the grid UQM lights none).</summary>
    public MeleeOption Option { get; private set; } = MeleeOption.Battle;

    /// <summary>The grid's side; Load's and Save's while they're at it.</summary>
    public MeleePlace Side { get; private set; }

    /// <summary>The grid's row in its side: 0, 1, or <see cref="Rows"/> on the team's name (whose <see cref="Column"/> is where up or down comes back to).</summary>
    public int Row { get; private set; }

    public int Column { get; private set; }

    /// <summary>The grid's slot (GetShipIndex), or null on the team's name.</summary>
    public int? Slot => Row < Rows ? Row * Columns + Column : null;

    /// <summary>The pick's ship, in <see cref="MeleeSetupState.Pick"/>.</summary>
    public MeleeShip PickShip { get; private set; } = MeleeShip.None;

    /// <summary>The ship's panel. It stays as it was when the grid is left.</summary>
    public MeleePanel Panel { get; private set; } = MeleePanel.Blank;

    /// <summary>The name being typed, in <see cref="MeleeSetupState.Name"/>.</summary>
    public TextEntry? NameEntry { get; private set; }

    /// <summary>Load's list: the prebuilt teams, then the player's files'.</summary>
    public IReadOnlyList<MeleeTeam> LoadTeams { get; private set; }

    /// <summary>The first team of the list shown, of <see cref="LoadViewSize"/> at most.</summary>
    public int LoadTop { get; private set; }

    /// <summary>The list's cursor, kept from one opening to the next; on a team just saved.</summary>
    public int LoadCursor { get; private set; }

    /// <summary>"Saving . . ." is up: a team was saved in the last turn (UQM's is up while it writes; the port's until the next turn).</summary>
    public bool SavingShown { get; private set; }

    /// <summary>What was wrong with the player's team files when they were last listed, or, while its box is up, with a save that failed: for the log.</summary>
    public IReadOnlyList<string> Problems => _problems;

    /// <summary>The last turn's menu sounds, in order (one channel: the last is heard).</summary>
    public IReadOnlyList<MenuSound> Sounds => _sounds;

    /// <summary>
    /// Whether a side's team may be changed here (stage 6d item 8: a player's
    /// own sides', rule 23); none: both. One that may not fails with its
    /// sound (<see cref="Refused"/>); saving it is no change.
    /// </summary>
    public Func<MeleePlace, bool>? MayEdit { get; set; }

    /// <summary>Whether Battle! may be chosen here at all (a guest who only watches may not); none: it may.</summary>
    public Func<bool>? MayConfirm { get; set; }

    /// <summary>What a side's control chosen here becomes, where others are in the melee: its next control, or null, unchanged (a guest's, who asks the host); none: UQM's next one.</summary>
    public Func<MeleePlace, MeleeControl?>? Controls { get; set; }

    /// <summary>Whether a confirmed battle waits for others to confirm it (UQM's netmelee); none: it starts at the next turn.</summary>
    public Func<bool>? Held { get; set; }

    /// <summary>Whether two computers' battle starts by itself (<see cref="AttractDelay"/>); none: it does.</summary>
    public Func<bool>? Attract { get; set; }

    /// <summary>Whether the last turn's keys asked for something this player may not do (<see cref="MayEdit"/>, <see cref="MayConfirm"/>).</summary>
    public bool Refused { get; private set; }

    /// <summary>The line under the fleets (UQM's status message, MELEE_STATUS): drawn with the next turn's changes. Empty for none.</summary>
    public string Status { get; set; } = "";

    /// <summary>The last turn's changes to the setup, made here.</summary>
    public IReadOnlyList<MeleeEdit> Edits => _edits;

    /// <summary>A turn of the screen's loop at <paramref name="now"/> (DoInput's: the keys' pulses, their sound, then what they do).</summary>
    public void Step(long now)
    {
        _sounds.Clear();
        _edits.Clear();
        SavingShown = Refused = false;
        Now = now;
        if (State is MeleeSetupState.Battle or MeleeSetupState.Closed)
            return;
        Input.Update(now);
        if (State == MeleeSetupState.SaveProblem)
        {   // not DoInput's: no sounds
            ProblemTurn();
            return;
        }
        if (Input.FrameSound() is MenuSound sound)
            _sounds.Add(sound);
        switch (State)
        {
            case MeleeSetupState.Menu:
                MenuTurn(now);
                break;
            case MeleeSetupState.Grid:
                GridTurn(now);
                break;
            case MeleeSetupState.Name:
                NameTurn();
                break;
            case MeleeSetupState.Pick:
                PickTurn();
                break;
            case MeleeSetupState.Load:
                LoadTurn(now);
                break;
            case MeleeSetupState.Confirm:
                ConfirmTurn(now);
                break;
        }
    }

    /// <summary>The battle is over (StartMelee's return): the screen opens again at the next turn, on Battle!, the keys of the battle forgotten.</summary>
    public void BattleOver()
    {
        if (State != MeleeSetupState.Battle)
            return;
        State = MeleeSetupState.Menu;
        _opening = true;
        Input.SetMenuSounds(MenuPair.None);   // the battle's (battle.c, pickmele.c)
        Input.Flush();
    }

    /// <summary>The screen closed from outside (CHECK_ABORT: F10), wherever it is: a name or a pick given up.</summary>
    public void Close() => Leave(MeleeSetupState.Closed);

    /// <summary>The battle begins from outside, wherever the screen is (those on the sides have confirmed it): a name or a pick given up, the screen waiting for <see cref="BattleOver"/>.</summary>
    public void Begin()
    {
        if (State != MeleeSetupState.Battle)
            Leave(MeleeSetupState.Battle);
    }

    /// <summary>A confirmation taken back from outside: false if there's none.</summary>
    public bool TakeBack()
    {
        if (State != MeleeSetupState.Confirm)
            return false;
        State = MeleeSetupState.Menu;
        return true;
    }

    private void Leave(MeleeSetupState to)
    {
        if (State == MeleeSetupState.Closed)
            return;
        _sounds.Clear();
        _edits.Clear();
        SavingShown = false;
        _closing = true;
        switch (State)
        {
            case MeleeSetupState.Name:
                EndName(taken: false);
                break;
            case MeleeSetupState.Pick:
                EndPick(taken: false);
                break;
            case MeleeSetupState.SaveProblem:
                SaveOver();
                break;
        }
        State = to;
        _closing = false;
    }

    /// <summary>
    /// A change from elsewhere (Melee_RemoteChange_*), shown where it shows:
    /// the panel follows the grid's slot. It takes back a Battle! being
    /// confirmed (confirmationCancelled; rule 23 of the stage 6 plan), so a
    /// fleet emptied then starts none. False if it changes nothing.
    /// </summary>
    public bool Apply(MeleeEdit edit) => Apply(edit.Of(Setup));

    /// <summary>The whole setup from elsewhere, as <see cref="Apply(MeleeEdit)"/>.</summary>
    public bool Apply(MeleeSetup changed)
    {
        if (changed == Setup)
            return false;
        var before = Setup;
        Setup = changed;
        if (State == MeleeSetupState.Grid && Slot is int slot && Setup[Side].Team[slot] != before[Side].Team[slot])
            ShowSlot();
        TakeBack();
        return true;
    }

    // Whether a side's team may be changed: if not, with the failure's sound.
    private bool Editable(MeleePlace side)
    {
        if (MayEdit?.Invoke(side) != false)
            return true;
        Refuse();
        return false;
    }

    private void Refuse()
    {
        Refused = true;
        _sounds.Add(MenuSound.Failure);
    }

    // Melee_LocalChange_*: every change made on this screen (none to a side lost meanwhile, a name or a pick half done).
    private void Change(MeleeEdit edit)
    {
        if (edit is not MeleeEdit.Control && !Editable(edit.Side) || !Apply(edit))
            return;
        _edits.Add(edit);
        Draw(MeleeDraw.Setup);
    }

    private void Draw(MeleeDraw what)
    {
        if (!_closing)
            Drawing?.Invoke(what);
    }

    private bool Pulsed(MenuKeys keys) => Input.IsPulsed(keys);

    // ------------------------------------------------------------ the menu

    // DoMelee.
    private void MenuTurn(long now)
    {
        Input.SetMenuSounds(MenuPair.Menu);
        if (_opening)
        {
            _opening = false;
            Option = MeleeOption.Battle;
            Panel = MeleePanel.Blank;   // InitMelee: the screen drawn afresh
            Draw(MeleeDraw.Screen);
            _lastInput = now;
            return;
        }
        Draw(MeleeDraw.Turn);
        if (Pulsed(MenuKeys.Cancel | MenuKeys.Left))
        {   // to the grid: its first slot by Cancel, the top fleet's last by Left
            _lastInput = now;
            Draw(MeleeDraw.Unlit);
            bool first = Pulsed(MenuKeys.Cancel);
            Side = MeleePlace.Top;
            Row = first ? 0 : Rows - 1;
            Column = first ? 0 : Columns - 1;
            State = MeleeSetupState.Grid;
            Input.SetMenuSounds(MenuPair.MeleeGrid);
            ShowSlot();
            Draw(MeleeDraw.Panel);
            Draw(MeleeDraw.Flash);
            return;
        }
        var option = Option;
        if (Pulsed(MenuKeys.Up))
        {
            _lastInput = now;
            if (option > MeleeOption.ControlsTop)
                --option;
        }
        else if (Pulsed(MenuKeys.Down))
        {
            _lastInput = now;
            if (option < MeleeOption.Quit)
                ++option;
        }
        bool attract = Setup.Top.IsComputer && Setup.Bottom.IsComputer && now - _lastInput > AttractDelay && Attract?.Invoke() != false;
        if (attract)
            option = MeleeOption.Battle;
        if (option != Option)
        {
            Draw(MeleeDraw.Unlit);
            Option = option;
            Draw(MeleeDraw.Lit);
        }
        if (attract || Pulsed(MenuKeys.Select))
            Take(Option);
        // Quit is out of the loop, and the save's problem still in it (its wait).
        if (State is not (MeleeSetupState.Closed or MeleeSetupState.SaveProblem))
            Draw(MeleeDraw.Flash);
    }

    // MeleeOptionSelect.
    private void Take(MeleeOption option)
    {
        switch (option)
        {
            case MeleeOption.Battle:
                // StartMeleeButtonPressed: each fleet must have a ship.
                if (MayConfirm?.Invoke() == false)
                    Refuse();
                else if (Setup.Top.Team.IsEmpty || Setup.Bottom.Team.IsEmpty)
                    _sounds.Add(MenuSound.Failure);
                else
                    State = MeleeSetupState.Confirm;
                break;
            case MeleeOption.LoadTop or MeleeOption.LoadBottom:
                Side = option == MeleeOption.LoadTop ? MeleePlace.Top : MeleePlace.Bottom;
                if (!Editable(Side))
                    break;
                State = MeleeSetupState.Load;
                Input.SetMenuSounds(MenuPair.MeleeLoad);
                Draw(MeleeDraw.Teams);
                Draw(MeleeDraw.TeamLit);
                break;
            case MeleeOption.SaveTop or MeleeOption.SaveBottom:
                Side = option == MeleeOption.SaveTop ? MeleePlace.Top : MeleePlace.Bottom;
                if (Setup[Side].Team.IsEmpty)
                    _sounds.Add(MenuSound.Failure);
                else
                    Save(Setup[Side].Team);
                break;
            case MeleeOption.ControlsTop or MeleeOption.ControlsBottom:
                var side = option == MeleeOption.ControlsTop ? MeleePlace.Top : MeleePlace.Bottom;
                if ((Controls is null ? NextControl(Setup[side].Control) : Controls(side)) is MeleeControl next)
                    Change(new MeleeEdit.Control(side, next));
                break;
            case MeleeOption.Quit:
                State = MeleeSetupState.Closed;
                break;
        }
    }

    // nextControlType.
    private static MeleeControl NextControl(MeleeControl control) => control switch
    {
        MeleeControl.Human => MeleeControl.Standard,
        MeleeControl.Standard => MeleeControl.Good,
        MeleeControl.Good => MeleeControl.Awesome,
        _ => MeleeControl.Human,
    };

    // DoConfirmSettings: UQM's netmelee waits here for the other side, as this does for the melee's other players (Held); alone it's a turn to think better of it.
    private void ConfirmTurn(long now)
    {
        if (Pulsed(MenuKeys.Cancel))
            State = MeleeSetupState.Menu;
        else if (Pulsed(MenuKeys.Left | MenuKeys.Up | MenuKeys.Down))
        {   // the key does what it does in the menu at once
            State = MeleeSetupState.Menu;
            MenuTurn(now);
        }
        else if (Held?.Invoke() == true)
            Draw(MeleeDraw.Turn);   // netInput's: a change takes it back
        else
            State = MeleeSetupState.Battle;
    }

    // ------------------------------------------------------------ the fleets' grid

    // UpdateCurrentShip.
    private void ShowSlot() => Panel = Slot is int slot ? MeleePanel.Of(Setup[Side].Team[slot]) : MeleePanel.TeamName;

    // DoEdit.
    private void GridTurn(long now)
    {
        Input.SetMenuSounds(MenuPair.MeleeGrid);
        Draw(MeleeDraw.Turn);
        if (Pulsed(MenuKeys.Cancel) || (Pulsed(MenuKeys.Right) && (Column == Columns - 1 || Slot is null)))
        {
            Draw(MeleeDraw.Unlit);
            State = MeleeSetupState.Menu;
            Option = MeleeOption.Battle;
            _lastInput = now;
        }
        else if (Pulsed(MenuKeys.Select) && !Editable(Side))
            Draw(MeleeDraw.Unlit);
        else if (Slot is int slot && Pulsed(MenuKeys.Select))
        {   // BuildPickShip
            Draw(MeleeDraw.Unlit);
            Input.Flush();
            PickShip = Setup[Side].Team[slot] is var ship && ship == MeleeShip.None ? 0 : ship;
            Panel = MeleePanel.Of(PickShip);
            State = MeleeSetupState.Pick;
            Draw(MeleeDraw.Pick);
            return;
        }
        else if (Slot is not null && Pulsed(MenuKeys.Special))
        {
            // UQM's "Should we display a ship spin?": it does nothing, nor do the keys with it.
            Draw(MeleeDraw.Unlit);
        }
        else if (Slot is not null && Pulsed(MenuKeys.Delete) && !Editable(Side))
            Draw(MeleeDraw.Unlit);
        else if (Slot is int emptied && Pulsed(MenuKeys.Delete))
        {
            Draw(MeleeDraw.Unlit);
            Change(new MeleeEdit.Ship(Side, emptied, MeleeShip.None));
            AdvanceCursor();
            ShowSlot();
            Draw(MeleeDraw.Panel);
        }
        else if (Slot is null && Pulsed(MenuKeys.Select))
        {   // DoTextEntry's start
            NameEntry = new TextEntry(Setup[Side].Team.Name, MeleeTeam.MaxNameBytes + 1, _joystick, cursor: 0)
            {
                Changed = NameChanged,
            };
            State = MeleeSetupState.Name;
            Draw(MeleeDraw.Name);
            Input.EnterCharacterMode();
            Input.Flush();
            return;
        }
        else
            MoveInGrid();
        Draw(MeleeDraw.Flash);
    }

    // OnTeamNameChange: refused if it's too wide (DrawTeamString), or else drawn.
    private bool NameChanged(TextEntry entry)
    {
        if (_nameWidth is not null && _nameWidth(entry.Text) + 2 >= NameWidth)
            return false;
        Draw(MeleeDraw.Name);
        return true;
    }

    private void MoveInGrid()
    {
        var (side, row, column) = (Side, Row, Column);
        if (Pulsed(MenuKeys.Left))
            column = Math.Max(column - 1, 0);
        else if (Pulsed(MenuKeys.Right))
            column = Math.Min(column + 1, Columns - 1);
        if (Pulsed(MenuKeys.Up))
        {
            if (row > 0)
                --row;
            else if (side == MeleePlace.Bottom)
                (side, row) = (MeleePlace.Top, Rows);
        }
        else if (Pulsed(MenuKeys.Down))
        {
            if (row < Rows)
                ++row;
            else if (side == MeleePlace.Top)
                (side, row) = (MeleePlace.Bottom, 0);
        }
        if ((side, row, column) == (Side, Row, Column))
            return;
        Draw(MeleeDraw.Unlit);
        (Side, Row, Column) = (side, row, column);
        ShowSlot();
        Draw(MeleeDraw.Panel);
    }

    // AdvanceCursor: to the next slot, the fleet's last the end.
    private void AdvanceCursor()
    {
        if (Column < Columns - 1)
            ++Column;
        else if (Row < Rows - 1)
        {
            ++Row;
            Column = 0;
        }
    }

    // A turn of DoTextEntry.
    private void NameTurn()
    {
        Draw(MeleeDraw.Turn);
        var step = Input.StepText(NameEntry!);
        for (int i = 0; i < NameEntry!.Refusals; ++i)
            _sounds.Add(MenuSound.Failure);
        if ((step & (TextEntryStep.Done | TextEntryStep.Cancelled)) != 0)
            EndName((step & TextEntryStep.Done) != 0);
    }

    private void EndName(bool taken)
    {
        string name = NameEntry!.Text;
        NameEntry = null;
        State = MeleeSetupState.Grid;
        Input.Flush();
        Input.ExitCharacterMode();
        // The name typed over is the one shown: bytes of it that aren't UTF-8 stay unless it's changed.
        if (taken && name != Setup[Side].Team.Name)
            Change(new MeleeEdit.Name(Side, name));
        else
            Draw(MeleeDraw.NameLeft);
    }

    // ------------------------------------------------------------ the ship pick

    // DoPickShip.
    private void PickTurn()
    {
        Input.SetMenuSounds(MenuPair.Menu);
        if (Pulsed(MenuKeys.Select | MenuKeys.Cancel))
        {
            EndPick(taken: !Pulsed(MenuKeys.Cancel));
            Draw(MeleeDraw.Flash);
            return;
        }
        if (Pulsed(MenuKeys.Special))
            return;   // UQM's ship spin (DoShipSpin), which the port hasn't
        int column = (int)PickShip % PickColumns, row = (int)PickShip / PickColumns;
        if (Pulsed(MenuKeys.Left))
            column = (column + PickColumns - 1) % PickColumns;
        else if (Pulsed(MenuKeys.Right))
            column = (column + 1) % PickColumns;
        if (Pulsed(MenuKeys.Up))
            row = (row + PickRows - 1) % PickRows;
        else if (Pulsed(MenuKeys.Down))
            row = (row + 1) % PickRows;
        var ship = (MeleeShip)(row * PickColumns + column);
        if (ship != PickShip)
        {
            Draw(MeleeDraw.Unlit);
            PickShip = ship;
            Panel = MeleePanel.Of(ship);
            Draw(MeleeDraw.Panel);
        }
        Draw(MeleeDraw.Flash);
    }

    // BuildPickShipPopup's end.
    private void EndPick(bool taken)
    {
        if (taken)
        {
            Change(new MeleeEdit.Ship(Side, Slot!.Value, PickShip));
            AdvanceCursor();
        }
        PickShip = MeleeShip.None;
        State = MeleeSetupState.Grid;
        Draw(MeleeDraw.PickLeft);
        ShowSlot();
        Draw(MeleeDraw.Panel);
    }

    // ------------------------------------------------------------ Load and Save

    // LoadTeamList.
    private void ListTeams()
    {
        _problems = new List<string>();
        _saved = _files?.List(_problems) ?? Array.Empty<TeamFile>();
        LoadTeams = _prebuilt.Concat(_saved.Select(f => f.Team)).ToArray();
    }

    // DoLoadTeam.
    private void LoadTurn(long now)
    {
        Input.SetMenuSounds(MenuPair.MeleeLoad);
        if (Pulsed(MenuKeys.Select | MenuKeys.Cancel))
        {
            if (Pulsed(MenuKeys.Select))
                Change(new MeleeEdit.Team(Side, LoadTeams[LoadCursor]));
            State = MeleeSetupState.Menu;
            _lastInput = now;
            Draw(MeleeDraw.TeamsLeft);
            return;
        }
        int count = LoadTeams.Count, top = LoadTop, cursor = LoadCursor;
        if (Pulsed(MenuKeys.Up))
        {
            cursor = Math.Max(cursor - 1, 0);
            if (cursor < top)
                top = Math.Max(top - LoadViewSize, 0);
        }
        else if (Pulsed(MenuKeys.Down))
        {
            cursor = Math.Min(cursor + 1, count - 1);
            if (cursor >= top + LoadViewSize)
                top += LoadViewSize;
        }
        else if (Pulsed(MenuKeys.PageUp))
        {
            cursor = Math.Max(cursor - LoadViewSize, 0);
            top = Math.Max(top - LoadViewSize, 0);
        }
        else if (Pulsed(MenuKeys.PageDown))
        {
            if (cursor + LoadViewSize < count)
            {
                cursor += LoadViewSize;
                top += LoadViewSize;
            }
            else
            {
                cursor = count - 1;
                if (top + LoadViewSize < count)
                    top = count - LoadViewSize;
            }
        }
        if (cursor != LoadCursor)
        {   // the view moves only with the cursor
            if (top == LoadTop)
                Draw(MeleeDraw.TeamUnlit);
            else
            {
                LoadTop = top;
                Draw(MeleeDraw.Teams);
            }
            LoadCursor = cursor;
        }
        Draw(MeleeDraw.TeamFlash);
    }

    // DoSaveTeam.
    private void Save(MeleeTeam team)
    {
        SavingShown = true;
        Draw(MeleeDraw.Saving);
        LoadTop = LoadCursor = 0;
        _savedAs = TeamFiles.FileNameOf(team);
        string? error = "there's no folder for teams";
        if (_files is not null && _files.TrySave(team, out error))
        {
            SaveOver();
            return;
        }
        _problems = new List<string> { $"\"{team.Name}\" wasn't saved: {error}" };
        State = MeleeSetupState.SaveProblem;
        _awaitRelease = true;
        Draw(MeleeDraw.SaveProblem);
    }

    // SaveProblem's WaitForAnyButton: first none held, then any (UQM's fire keys too, which are the game's).
    private void ProblemTurn()
    {
        bool any = Input.Current != MenuKeys.None;
        if (_awaitRelease)
            _awaitRelease = any;
        else if (any)
        {
            State = MeleeSetupState.Menu;
            Draw(MeleeDraw.SaveProblemLeft);
            SaveOver();
            Draw(MeleeDraw.Flash);
        }
    }

    // The list as it is now, on the team saved (SelectTeamByFileName).
    private void SaveOver()
    {
        ListTeams();
        for (int i = 0; i < _saved.Count; ++i)
        {
            if (_savedAs is null || !SameFile(_saved[i].FileName, _savedAs))
                continue;
            LoadCursor = _prebuilt.Count + i;
            LoadTop = Math.Max(LoadCursor - LoadViewSize / 2, 0);   // RefocusView
            break;
        }
        _savedAs = null;
    }

    // strcasecmp: UQM takes the first file that differs only in the letters' case.
    private static bool SameFile(string a, string b) => a.Length == b.Length && a.Zip(b).All(p => Lower(p.First) == Lower(p.Second));

    private static char Lower(char c) => c is >= 'A' and <= 'Z' ? (char)(c + 32) : c;
}
