// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/melee.c:
// InitMelee, RepairMeleeFrame, DrawTeams, DrawShipBox, DrawControls,
// DrawTeamString, DrawFleetValue, Deselect, Select, Melee_flashSelection,
// DrawMeleeShipStrings, Melee_UpdateView_*; buildpick.c: DrawPickFrame,
// DrawPickIcon; loadmele.c: DrawFileStrings, DrawFileString,
// SelectFileString, flashSelectedTeam; src/uqm/gameopt.c ConfirmSaveLoad;
// save.c SaveProblem), Copyright Paul Reiche, Fred Ford and Toys for Bob,
// Inc. 1992-2002, and the UQM contributors, under the GNU GPL 2 or later.

using System.Globalization;
using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Melee;
using Crateris.Core.Session;
using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>
/// Super Melee's setup screen as UQM draws it (stage 6d item 4), over the
/// whole screen: both fleets' ship boxes, names and values, each side's
/// control, the menu's entries, the ship's panel, the ship pick, Load's
/// list and Save's boxes. It draws what <see cref="Screen"/> asks for as its
/// turns go (<see cref="MeleeSetupScreen.Drawing"/>, taken over here) onto
/// the canvas, by changes as UQM does: a view paints what each turn adds to
/// <see cref="UqmCanvas.Drawn"/> over a raster it keeps
/// (<see cref="ScreenRaster"/>), "Saving . . ." and its problem keeping the
/// rectangle under them there.
///
/// A change from elsewhere (<see cref="MeleeSetupScreen.Apply"/>) is drawn at
/// the next turn of the menu, the grid or a name typed, where UQM's netmelee
/// hears of them; one that comes in the pick, in Load's list or under a save
/// problem's box waits for its end.
/// </summary>
public sealed class MeleeSetupDrawing
{
    public const string MenuSheet = "graphics.meleemenu";

    /// <summary>FLASH_RATE: what the cursor is on is lit or unlit every ninth of a second (ticks).</summary>
    public const int FlashRate = MenuInput.OneSecond / 9;

    // graphics.meleemenu's frames.
    private const int BackgroundFrame = 0, PickFrame = 27, LoadFrame = 28;

    private const int BoxX = 2, BoxY = 21, BoxSize = 34, BoxSpace = 1;   // MELEE_X_OFFS and so on
    private const int Rows = MeleeSetupScreen.Rows, Columns = MeleeSetupScreen.Columns;
    private const int TeamX = 5, TeamY = 34, TeamHeight = 32;   // FILE_STRING_ORIGIN_X, FILE_STRING_ORIGIN_Y, ENTRY_HEIGHT
    private const int TinyTextHeight = 9;

    private static Rgb C(int r, int g, int b) => Rgb.From15((byte)r, (byte)g, (byte)b);

    private static readonly Rgb Black = C(0, 0, 0), White = C(0x1F, 0x1F, 0x1F),
        NameText = C(0x0F, 0x10, 0x1B), NameTextLit = C(0x17, 0x18, 0x1D), NameTyped = C(0x14, 0x00, 0x14),
        BoxTopLeft = C(0x00, 0x00, 0x09), BoxBottomRight = C(0x00, 0x00, 0x0E), BoxInside = C(0x00, 0x00, 0x0C),
        StatusText = C(0x00, 0x14, 0x00), LitTopLeft = C(0x07, 0x00, 0x0C), LitBottomRight = C(0x0C, 0x00, 0x14), LitInside = C(0x0A, 0x00, 0x11);

    private readonly UqmCanvas _c;
    private readonly BattleStatus _status;
    private readonly ShipDescriptions _ships;
    private readonly Func<int, string> _gs;
    private readonly Func<string, UqmFont> _font;
    private readonly Func<ShipDescription, int, string> _raceString;
    private MeleeSetup _shown;       // the setup as it's drawn
    private long _flashAt, _teamFlashAt;
    private bool _lit, _teamLit;
    private URect? _saving, _problem;   // what's kept under each box
    private string _message = "";      // the status message drawn

    /// <summary>
    /// A drawing for a screen just made, before its first
    /// <see cref="MeleeSetupScreen.Step"/>, which draws it whole: put on a
    /// later one it draws only what changes, until a battle is over.
    /// </summary>
    /// <param name="canvas">What the screen is drawn on: its own.</param>
    /// <param name="screen">The screen; its <see cref="MeleeSetupScreen.Drawing"/> is set here.</param>
    /// <param name="ships">The ships: their icons, costs, crews and energies.</param>
    /// <param name="gameString">The game's strings.</param>
    /// <param name="font">The fonts by name (starcon, micro), to measure the boxes and the name typed.</param>
    /// <param name="raceString">A race's strings: 1 is its name on the ship's panel.</param>
    public MeleeSetupDrawing(UqmCanvas canvas, MeleeSetupScreen screen, ShipDescriptions ships, Func<int, string> gameString,
        Func<string, UqmFont> font, Func<ShipDescription, int, string> raceString)
    {
        _c = canvas;
        _status = new BattleStatus(canvas);
        Screen = screen;
        _ships = ships;
        _gs = gameString;
        _font = font;
        _raceString = raceString;
        _shown = screen.Setup;
        screen.Drawing = Draw;
    }

    public MeleeSetupScreen Screen { get; }

    /// <summary>What's been drawn, in order (the canvas's).</summary>
    public List<UqmDraw> Drawn => _c.Drawn;

    /// <summary>A name's width as <see cref="MeleeSetupScreen"/> asks for it: the micro font's TextRect.</summary>
    public static Func<string, int> NameWidth(UqmFont micro) => text => micro.TextRectDeltas(text).Width;

    private void Draw(MeleeDraw what)
    {
        var old = _c.SetContext(_c.Space);
        switch (what)
        {
            case MeleeDraw.Turn:
                PutBack(ref _saving);
                DrawChanges(here: false);
                DrawStatus();
                break;
            case MeleeDraw.Screen:
                InitMelee();
                break;
            case MeleeDraw.Unlit or MeleeDraw.Lit:
                Select(what == MeleeDraw.Lit);
                break;
            case MeleeDraw.Flash:
                if (Toggled(ref _flashAt, ref _lit))
                    Select(_lit);
                break;
            case MeleeDraw.Panel:
                DrawPanel();
                break;
            case MeleeDraw.Setup:
                DrawChanges(here: true);
                break;
            case MeleeDraw.Name:
                DrawNameTyped();
                break;
            case MeleeDraw.NameLeft:
                Repair(NameRect(Screen.Side));
                break;
            case MeleeDraw.Pick:
                DrawPick();
                break;
            case MeleeDraw.PickLeft:
                Repair(PickRect());
                break;
            case MeleeDraw.Teams:
                DrawTeamsList();
                break;
            case MeleeDraw.TeamUnlit or MeleeDraw.TeamLit:
                SelectTeam(what == MeleeDraw.TeamLit);
                break;
            case MeleeDraw.TeamFlash:
                if (Toggled(ref _teamFlashAt, ref _teamLit))
                    SelectTeam(_teamLit);
                break;
            case MeleeDraw.TeamsLeft:
                Repair(_c.FrameRect(MenuSheet, LoadFrame));
                break;
            case MeleeDraw.Saving:
                _saving = DrawSaving();
                break;
            case MeleeDraw.SaveProblem:
                PutBack(ref _saving);   // UQM's is up while it writes: it has failed by now
                _problem = SaveScreenDrawing.SaveProblem(_c, _gs, _font);   // in the space context, the whole screen here
                break;
            case MeleeDraw.SaveProblemLeft:
                PutBack(ref _problem);
                break;
        }
        _c.SetContext(old);
    }

    // The flashes' "Now >= NextTime": whether it's time, and then lit or not.
    private bool Toggled(ref long next, ref bool lit)
    {
        if (Screen.Now < next)
            return false;
        next = Screen.Now + FlashRate;
        lit = !lit;
        return true;
    }

    // ------------------------------------------------------------ the whole screen

    private void InitMelee()
    {
        _saving = _problem = null;
        _message = "";
        _shown = Screen.Setup;
        _c.SetClipRect(null);
        _c.SetBackground(Black);
        _c.Clear();
        var all = new URect(0, 0, UqmCanvas.ScreenWidth, UqmCanvas.ScreenHeight);
        _c.SetClipRect(all);
        Repair(all);
    }

    // RepairMeleeFrame: the screen drawn within a rectangle of it, whose top is brought to an even line.
    private void Repair(URect r)
    {
        if ((r.Y & 1) != 0)
        {
            --r.Y;
            ++r.H;
        }
        _c.Space.Within = r;
        Icon(BackgroundFrame);
        Icon(26);   // "Battle!", lit
        foreach (var side in new[] { MeleePlace.Top, MeleePlace.Bottom })
        {   // DrawTeams, whose DrawControls takes the side the other way round
            DrawControl(side == MeleePlace.Top ? MeleePlace.Bottom : MeleePlace.Top, lit: false);
            for (int slot = 0; slot < MeleeTeam.Slots; ++slot)
                DrawShipBox(side, slot, lit: false);
            DrawName(side, lit: false);
            DrawValue(side, lit: false);
        }
        if (Screen.State == MeleeSetupState.Pick)
            DrawPick();
        _c.Space.Within = null;
        if (r.X < StatusRect.X + StatusRect.W && r.X + r.W > StatusRect.X && r.Y < StatusRect.Y + StatusRect.H && r.Y + r.H > StatusRect.Y)
            _message = "";   // painted over: drawn again at the next turn
    }

    // MELEE_STATUS_*'s place for the status message, under the bottom fleet's name.
    private static readonly URect StatusRect = new(1, 201, Columns * (BoxSize + BoxSpace), 38);

    // DrawMeleeStatusMessage, when the message is another: UQM's netmelee's, the port's words (stage 6d item 8).
    private void DrawStatus()
    {
        if (Screen.Status == _message)
            return;
        Repair(StatusRect);
        _message = Screen.Status;
        _c.SetFont("micro");
        _c.SetForeground(StatusText);
        var font = _font("micro");
        int y = StatusRect.Y + font.Leading;
        foreach (string line in CaptainsLogScreen.Wrap(font, _message, StatusRect.W - 1))
        {
            if (y > StatusRect.Y + StatusRect.H)
                break;
            _c.Text(StatusRect.X + 1, y, TextAlign.Left, line);
            y += font.Leading;
        }
    }

    // DrawMeleeIcon: a frame of the menu's sheet, its place its hot spot's.
    private void Icon(int frame) => _c.Stamp(MenuSheet, frame, 0, 0);

    /// <summary>What the setup has that isn't drawn yet, as Melee_Change_* draws each change: the ships in order, each with the fleet's value, then the name.</summary>
    /// <param name="here">Changed on this screen: a control is the menu's entry, lit (nextControlType), unlike one from elsewhere.</param>
    private void DrawChanges(bool here)
    {
        foreach (var side in new[] { MeleePlace.Top, MeleePlace.Bottom })
        {
            var to = Screen.Setup[side];
            bool lit = here && Screen.State == MeleeSetupState.Menu
                && Screen.Option == (side == MeleePlace.Top ? MeleeOption.ControlsTop : MeleeOption.ControlsBottom);
            if (_shown[side].Control != to.Control)
            {
                _shown = _shown.With(side, _shown[side] with { Control = to.Control });
                DrawControl(side, lit);
            }
            for (int slot = 0; slot < MeleeTeam.Slots; ++slot)
            {
                if (_shown[side].Team[slot] == to.Team[slot])
                    continue;
                _shown = _shown.With(side, _shown[side] with { Team = _shown[side].Team.With(slot, to.Team[slot]) });
                if (to.Team[slot] == MeleeShip.None)
                    Repair(BoxRect(side, slot));
                else
                    DrawShipBox(side, slot, lit: false);
                Repair(ValueRect(side));
                if (Screen.State is MeleeSetupState.Grid or MeleeSetupState.Name && Screen.Side == side && Screen.Slot == slot)
                    DrawPanel();
            }
            if (_shown[side].Team.Equals(to.Team))
                continue;
            _shown = _shown.With(side, to);
            if (!(Screen.State == MeleeSetupState.Name && Screen.Side == side))   // the one typed is drawn when it's done
                Repair(NameRect(side));
        }
    }

    // ------------------------------------------------------------ what the cursor is on

    // Select and Deselect.
    private void Select(bool lit)
    {
        switch (Screen.State)
        {
            case MeleeSetupState.Pick:
                DrawPickIcon(Screen.PickShip, erased: lit);
                break;
            case MeleeSetupState.Grid when Screen.Slot is int slot:
                DrawShipBox(Screen.Side, slot, lit);
                break;
            case MeleeSetupState.Grid:
                DrawName(Screen.Side, lit);
                DrawValue(Screen.Side, lit);
                break;
            default:
                SelectOption(lit);
                break;
        }
    }

    private void SelectOption(bool lit)
    {
        switch (Screen.Option)
        {
            case MeleeOption.ControlsTop or MeleeOption.ControlsBottom:
                DrawControl(Screen.Option == MeleeOption.ControlsTop ? MeleePlace.Top : MeleePlace.Bottom, lit);
                break;
            case MeleeOption.SaveTop:
                Icon(lit ? 20 : 18);
                break;
            case MeleeOption.LoadTop:
                Icon(lit ? 19 : 17);
                break;
            case MeleeOption.Battle:
                Icon(lit ? 26 : 25);
                break;
            case MeleeOption.LoadBottom:
                Icon(lit ? 24 : 22);
                break;
            case MeleeOption.SaveBottom:
                Icon(lit ? 23 : 21);
                break;
            case MeleeOption.Quit:
                Icon(lit ? 30 : 29);
                break;
        }
    }

    // DrawControls.
    private void DrawControl(MeleePlace side, bool lit)
    {
        int bottom = (int)side;   // 1 - which_side
        var control = _shown[side].Control;
        if (control == MeleeControl.Guest)
            Icon(31 + (lit ? 1 : 0) + 2 * bottom);   // "Network Control"
        else
            Icon(1 + 8 * bottom + (lit ? 4 : 0) + (int)control);
    }

    // ------------------------------------------------------------ the fleets

    // GetShipBox.
    private static URect BoxRect(MeleePlace side, int slot) => new(BoxX + slot % Columns * (BoxSize + BoxSpace),
        BoxY + (int)side * (BoxY + BoxSpace + Rows * (BoxSize + BoxSpace)) + slot / Columns * (BoxSize + BoxSpace), BoxSize, BoxSize);

    private void DrawShipBox(MeleePlace side, int slot, bool lit)
    {
        var ship = _shown[side].Team[slot];
        var r = BoxRect(side, slot);
        if (lit)
            _c.StarConBox(r, 1, LitTopLeft, LitBottomRight, ship != MeleeShip.None, LitInside);
        else
            _c.StarConBox(r, 1, BoxTopLeft, BoxBottomRight, ship != MeleeShip.None, BoxInside);
        if (ship != MeleeShip.None && _ships[ship.Id()].Graphics.MeleeIcon is { } icon)
            _c.Stamp(icon, 0, r.X + (r.W >> 1), r.Y + (r.H >> 1));
    }

    private static int NameY(MeleePlace side) => ((int)side + 1) * (BoxY + ((BoxSize + BoxSpace) * Rows + 2));

    // GetTeamStringRect and GetFleetValueRect.
    private static URect NameRect(MeleePlace side) => new(BoxX - 1, NameY(side), MeleeSetupScreen.NameWidth, 13);

    private static URect ValueRect(MeleePlace side) => new(BoxX + Columns * (BoxSize + BoxSpace) - 30, NameY(side), 29, 13);

    private void DrawValue(MeleePlace side, bool lit)
    {
        var r = ValueRect(side);
        _c.SetFont("micro");
        _c.SetForeground(lit ? NameTextLit : NameText);
        _c.Text(r.X + r.W, r.Y + r.H - 3, TextAlign.Right, Number(_shown[side].Team.Value(_ships)));
    }

    // DrawTeamString, but for its editing state.
    private void DrawName(MeleePlace side, bool lit)
    {
        var r = NameRect(side);
        _c.SetFont("micro");
        _c.SetForeground(lit ? NameTextLit : NameText);
        _c.Text(r.X + 1, r.Y + r.H - 3, TextAlign.Left, _shown[side].Team.Name);
    }

    // DrawTeamString's editing state: the name on its colour, the cursor before a character, or over it as a block with the joystick's alphabet.
    private void DrawNameTyped()
    {
        var entry = Screen.NameEntry!;
        var r = NameRect(Screen.Side);
        _c.SetFont("micro");
        string text = entry.Text;
        var (_, textWidth, _, _, count, deltas) = _font("micro").TextRectDeltas(text);
        if (textWidth + 2 >= r.W)
            return;   // one that came so (a file's): it stays as it was until it's short enough
        _c.SetForeground(NameTyped);
        _c.FillRect(r);
        int at = entry.Cursor, x = r.X + deltas.Take(at).Sum(d => d), width = 1;
        if (at < count)
        {
            --x;
            if (entry.JoystickMode)
                width = deltas[at] + (at + 1 == count ? 2 : 1);
        }
        _c.SetForeground(White);
        _c.FillRect(new URect(x + 1, r.Y + 1, width, r.H - 2));
        _c.SetForeground(Black);
        _c.Text(r.X + 1, r.Y + r.H - 3, TextAlign.Left, text);
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    // ------------------------------------------------------------ the ship's panel

    // DrawMeleeShipStrings: the status area's ship panel moved over the menu's Battle!.
    private void DrawPanel()
    {
        var old = _c.SetContext(_c.Status);
        var clip = _c.Status.Clip;
        var status = _c.ClipRect;
        _c.SetClipRect(new URect(status.X - 32 + 29, status.Y + 76, status.W, BattleStatus.ShipInfoHeight));
        if (Screen.Panel is { Kind: MeleePanelKind.Ship, Ship: var ship })
        {
            var d = _ships[ship.Id()];
            _status.Melee(new StatusShip(d.Graphics.Icons, null, d.MaxCrew, d.MaxEnergy, (d.Flags & ShipFlags.CrewImmune) != 0,
                PlayerCaptain: false, Sis: false, _raceString(d, 1), Number(d.Cost)), d.Crew, d.Energy);
        }
        else
        {
            _status.Clear();
            _c.SetFont("starcon");
            _c.SetForeground(Black);
            _c.Outline(new URect(3, 4, 57, 60));
            int words = GameStrings.MeleeBase + (Screen.Panel.Kind == MeleePanelKind.TeamName ? 2 : 0);   // "Team", "Name" or "Empty", "Slot"
            _c.Text(BattleStatus.StatusWidth >> 1, 32, TextAlign.Center, _gs(words));
            _c.Text(BattleStatus.StatusWidth >> 1, 32 + TinyTextHeight, TextAlign.Center, _gs(words + 1));
        }
        _c.SetClipRect(clip);
        _c.SetContext(old);
    }

    // ------------------------------------------------------------ the ship pick

    // DrawPickFrame's place for the pick: across the fleets' middle, at the bottom for the top fleet and at the top for the bottom one.
    private URect PickRect()
    {
        var frame = _c.FrameRect(MenuSheet, PickFrame);
        URect first = BoxRect(MeleePlace.Top, 0), last = BoxRect(MeleePlace.Bottom, MeleeTeam.Slots - 1);
        int width = last.X + last.W - first.X, height = last.Y + last.H - first.Y;
        return new URect(first.X + ((width - frame.W) >> 1), first.Y + (Screen.Side == MeleePlace.Top ? height - frame.H : 0), frame.W, frame.H);
    }

    // UQM makes the grid with its ships once (BuildBuildPickFrame) and stamps that: here it's drawn each time.
    private void DrawPick()
    {
        var frame = _c.FrameRect(MenuSheet, PickFrame);
        var r = PickRect();
        _c.Stamp(MenuSheet, PickFrame, r.X - frame.X, r.Y - frame.Y);
        foreach (var ship in MeleeShips.All)
            DrawPickIcon(ship, erased: false);
        DrawPanel();
    }

    // DrawPickIcon: a ship in the pick, or its shape in black (its flash).
    private void DrawPickIcon(MeleeShip ship, bool erased)
    {
        if (_ships[ship.Id()].Graphics.Icons is not { } icons)
            return;
        var r = PickRect();
        int x = r.X + 20 + (int)ship % MeleeSetupScreen.PickColumns * 18, y = r.Y + 5 + (int)ship / MeleeSetupScreen.PickColumns * 18;
        if (!erased)
        {
            _c.Stamp(icons, 0, x, y);
            return;
        }
        var color = _c.SetForeground(Black);
        _c.FilledStamp(icons, 0, x, y);
        _c.SetForeground(color);
    }

    // ------------------------------------------------------------ Load's list

    // DrawFileStrings.
    private void DrawTeamsList()
    {
        _c.SetFont("micro");
        Icon(LoadFrame);
        for (int i = 0; i < MeleeSetupScreen.LoadViewSize && Screen.LoadTop + i < Screen.LoadTeams.Count; ++i)
        {
            var team = Screen.LoadTeams[Screen.LoadTop + i];
            int y = TeamY + i * TeamHeight;
            DrawTeamStrings(team, y, lit: false);
            int x = TeamX + 1;
            foreach (var ship in team.Ships)
            {
                if (ship == MeleeShip.None)
                    continue;
                if (_ships[ship.Id()].Graphics.Icons is { } icons)
                    _c.Stamp(icons, 0, x, y + 4);
                x += 17;
            }
        }
    }

    // SelectFileString.
    private void SelectTeam(bool lit)
    {
        _c.SetFont("micro");
        DrawTeamStrings(Screen.LoadTeams[Screen.LoadCursor], TeamY + (Screen.LoadCursor - Screen.LoadTop) * TeamHeight, lit);
    }

    // DrawFileString's name and value.
    private void DrawTeamStrings(MeleeTeam team, int y, bool lit)
    {
        _c.SetForeground(lit ? NameTextLit : NameText);
        _c.Text(TeamX, y, TextAlign.Left, team.Name);
        _c.Text(TeamX + Columns * (BoxSize + BoxSpace) - 1, y, TextAlign.Right, Number(team.Value(_ships)));
    }

    // ------------------------------------------------------------ Save's boxes

    private void PutBack(ref URect? kept)
    {
        if (kept is not URect r)
            return;
        var old = _c.SetContext(_c.Screen);
        _c.Restore(r);
        _c.SetContext(old);
        kept = null;
    }

    // ConfirmSaveLoad's "Saving . . .", at the screen's middle.
    private URect? DrawSaving()
    {
        var old = _c.SetContext(_c.Screen);
        var kept = SaveScreenDrawing.ConfirmSaveLoad(_c, _gs, _font, saving: true);
        _c.SetContext(old);
        return kept;
    }
}
