// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/gameopt.c: PickGame,
// RedrawPickDisplay, DrawBlankSavegameDisplay, DrawSaveLoad,
// DrawSavegameSummary, DrawSavegameCargo, DrawGameSelection,
// DrawSaveNameString, NameSaveGame, SaveLoadGame, ConfirmSaveLoad;
// save.c: SaveProblem, SaveProblemMessage; sis.c: DateToString;
// planets/lander.c: InitLander), Copyright Paul Reiche, Fred Ford and
// Toys for Bob, Inc. 1992-2002, and the UQM contributors, under the GNU
// GPL 2 or later.

using System.Globalization;
using System.Text;
using Crateris.Core.Content;
using Crateris.Core.Starbase;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Presentation;

/// <summary>
/// Where a save is, as DrawSavegameSummary writes it under the summary:
/// the cluster's name (FindStar's star near the save's place; empty for
/// none), the point it gives as "%03u.%01u : %03u.%01u" (the star's, or
/// the place's in hyperspace and QuasiSpace, universe units) and the
/// world's name (SS.PlanetName, for a save in orbit).
/// </summary>
public sealed record SummaryPlace(string Cluster, int X, int Y, string PlanetName);

/// <summary>What the status area's message showed when the screen opened (DrawStatusMessage's mode).</summary>
public enum StatusMessageMode
{
    /// <summary>SMM_DATE: the game's date.</summary>
    Date,
    /// <summary>SMM_RES_UNITS: the resource units (the starbase's).</summary>
    ResourceUnits,
}

/// <summary>
/// The game the save/load screen opens over: its date (the naming line's,
/// and the status message's in <see cref="StatusMessageMode.Date"/>), the
/// status message's mode and CHMMR_BOMB_STATE (the resource units'
/// UNLIMITED), and the flagship's and captain's default names (UQM's, for
/// a save that has none of its own).
/// </summary>
public sealed record SaveScreenGame(int Year, int Month, int Day, StatusMessageMode Mode, int BombState,
    string FlagshipName, string CommanderName);

/// <summary>
/// The save/load screen as UQM's PickGame draws it (stage 6a item 2), in
/// the space window: the slot's summary (DrawSavegameSummary: the status
/// area as sis.c draws it, at the window's middle, the devices, the cargo,
/// the lander and its upgrades, the resource units and credits, where the
/// save is), the list of the page's slots (DrawGameSelection), the Save or
/// Load title, the name typed in place with its cursor (DrawSaveNameString,
/// which refuses a name wider than its box), "Saving . . .", "Loading . .
/// .", and "Unable to save game!" (SaveProblem). It drives
/// <see cref="Screen"/> (what each key does) and draws what UQM draws for
/// it, the rectangles UQM keeps and puts back included, onto a canvas.
/// The autosaves at the top of the Load screen's list are the port's:
/// rows like the slots', numbered A1, A2, A3 and called "Autosave".
/// </summary>
public sealed class SaveScreenDrawing
{
    public const string PlayMenuSheet = StarbaseScreens.PlayMenuSheet, MiscDataSheet = "graphics.miscdata",
        LanderSheet = "graphics.lander";

    /// <summary>PickGame's SummaryFrame: PlayFrame's frame 39 (the bomb), the frames after it the screen's.</summary>
    public const int SummaryFrame = 39;

    private const int SummaryXOffs = 14, SummarySideOffs = 7, SavesPerPage = SaveCursor.PerPage;
    private const int ElementOrgY = 17, ElementSpacingY = 12, ElementSpacingX = 36;
    private const int FullCircleFacing = 16;   // ANGLE_TO_FACING (FULL_CIRCLE)
    private const int MaxScrounged = 50;

    private static Rgb C(int r, int g, int b) => Rgb.From15((byte)r, (byte)g, (byte)b);

    private static readonly Rgb Black = C(0, 0, 0), Selected = C(0x1B, 0x00, 0x1B), Unselected = C(0x00, 0x00, 0x14),
        CaptainNameText = C(0x16, 0x0B, 0x1F), Amounts = C(0x10, 0x00, 0x10), BoxLight = C(0x10, 0x10, 0x10),
        BoxDark = C(0x08, 0x08, 0x08), BoxInside = C(0x0A, 0x0A, 0x0A), BoxText = C(0x14, 0x14, 0x14);

    private static readonly Rgb[] CargoColors =
    {
        C(0x02, 0x0E, 0x13), C(0x19, 0x00, 0x00), C(0x10, 0x10, 0x10), C(0x03, 0x05, 0x1E), C(0x00, 0x18, 0x00),
        C(0x1B, 0x1B, 0x00), C(0x1E, 0x0D, 0x00), C(0x14, 0x00, 0x14), C(0x0F, 0x00, 0x19),
    };

    private readonly UqmCanvas _c;
    private readonly Func<int, string> _gs;
    private readonly Func<string, UqmFont> _font;
    private readonly Func<SaveSummary, SummaryPlace> _place;
    private readonly Func<string, int> _raceIndex;
    private readonly StarbaseScreens _status;
    private readonly Func<(IReadOnlyList<SaveSummary?> Slots, IReadOnlyList<SaveSummary> Autosaves)> _read;
    private URect? _screenKept, _messageKept;

    /// <summary>The game the screen is over (the date, RU or date, the bomb), as it is now: the next drawing uses it.</summary>
    public SaveScreenGame Game { get; set; }

    /// <param name="canvas">What the screen is drawn on.</param>
    /// <param name="screen">The screen's keys and state (its <see cref="SaveScreen.NameChanged"/> set here: the name's line drawn, or refused).</param>
    /// <param name="game">The game the screen opens over.</param>
    /// <param name="gameString">The game's strings (as drawn, and measured: the "Saving . . ." box, the name's width).</param>
    /// <param name="font">The fonts by name (starcon, tiny): TextRect's widths.</param>
    /// <param name="place">Where a save is (<see cref="SummaryPlace"/>).</param>
    /// <param name="races">Each race's look (the fleet's ships round the flagship).</param>
    /// <param name="raceIndex">A fleet ship's race's number (avail_race_q's), from a summary's.</param>
    /// <param name="read">LoadGameDescriptions: the slots and the autosaves read afresh.</param>
    public SaveScreenDrawing(UqmCanvas canvas, SaveScreen screen, SaveScreenGame game, Func<int, string> gameString,
        Func<string, UqmFont> font, Func<SaveSummary, SummaryPlace> place, Func<int, YardRace?> races, Func<string, int> raceIndex,
        Func<(IReadOnlyList<SaveSummary?> Slots, IReadOnlyList<SaveSummary> Autosaves)> read)
    {
        _c = canvas;
        Screen = screen;
        Game = game;
        _gs = gameString;
        _font = font;
        _place = place;
        _raceIndex = raceIndex;
        _read = read;
        _status = new StarbaseScreens(canvas, gameString, races);
        screen.NameChanged = e => DrawSaveName(e.Text, e.Cursor, edit: true, e.JoystickMode);
    }

    public SaveScreen Screen { get; }

    /// <summary>What's been drawn, in order (the canvas's).</summary>
    public List<UqmDraw> Drawn => _c.Drawn;

    /// <summary>SetFlashRect: the name's box while it's typed, in the screen's pixels; null for none.</summary>
    public URect? Flash { get; private set; }

    /// <summary>
    /// PickGame's opening: the space window kept as it stands, cleared, the
    /// cursor's slot's summary, the page and the Save or Load title.
    /// </summary>
    public void Open()
    {
        var old = _c.SetContext(_c.Space);
        _screenKept = _c.SaveRect(null);
        _c.SetBackground(Black);
        _c.Clear();
        RedrawPickDisplay();
        DrawSaveLoad();
        _c.SetContext(old);
    }

    /// <summary>A key and the characters typed with it: what the screen does, drawn.</summary>
    public SaveScreenResult Press(SaveKey? key, string? typed = null)
    {
        var old = _c.SetContext(_c.Space);
        var was = Screen.State;
        var r = Screen.Press(key, typed);
        switch (r)
        {
            case SaveScreenResult.Moved:
                RedrawPickDisplay();
                break;
            case SaveScreenResult.Closed:
                Close();
                break;
            case SaveScreenResult.Naming:
            {
                // NameSaveGame: the line in its editing state, the cursor where strlen puts it (see DrawSaveName).
                var name = Screen.Name!;
                DrawSaveName(name.Text, Encoding.UTF8.GetByteCount(name.Text), edit: true, joystick: false);
                var box = NameBox(Screen.Cursor.Index);
                Flash = new URect(box.X + UqmCanvas.SisOrgX, box.Y + UqmCanvas.SisOrgY, box.W, box.H);
                break;
            }
            case SaveScreenResult.Save:
                // The name taken: the line drawn as it stays, "Saving . . ." over the screen (its rectangle kept).
                Flash = null;
                DrawSaveName(Screen.Name!.Text, 0, edit: false, joystick: false);
                _messageKept = ConfirmSaveLoad(_c, _gs, _font, saving: true);
                break;
            case SaveScreenResult.Load:
                ConfirmSaveLoad(_c, _gs, _font, saving: false);
                break;
            case SaveScreenResult.BackToList when was == SaveScreenState.Naming:
                // The naming given up: the name's buffer emptied, the line drawn so; the list read and drawn afresh.
                Flash = null;
                DrawSaveName("", 0, edit: false, joystick: false);
                Reload();
                break;
            case SaveScreenResult.BackToList:
                // The save problem's key: the screen under the message put back; the list read and drawn afresh.
                _c.Restore(_messageKept!.Value);
                _messageKept = null;
                Reload();
                break;
        }
        _c.SetContext(old);
        return r;
    }

    /// <summary>
    /// How the save went (after <see cref="SaveScreenResult.Save"/>): the
    /// screen under "Saving . . ." put back; written, the screen closes (the
    /// space window put back); failed, "Unable to save game!" is up.
    /// </summary>
    public SaveScreenResult Saved(bool ok)
    {
        var old = _c.SetContext(_c.Space);
        var r = Screen.Saved(ok);
        _c.Restore(_messageKept!.Value);
        _messageKept = null;
        if (r == SaveScreenResult.Closed)
            Close();
        else
            _messageKept = SaveProblem(_c, _gs, _font);
        _c.SetContext(old);
        return r;
    }

    /// <summary>How the load went (after <see cref="SaveScreenResult.Load"/>): loaded, the screen is done (nothing put back); failed, the list read and drawn afresh.</summary>
    public SaveScreenResult Loaded(bool ok)
    {
        var old = _c.SetContext(_c.Space);
        var r = Screen.Loaded(ok);
        if (r == SaveScreenResult.BackToList)
            Reload();
        _c.SetContext(old);
        return r;
    }

    // PickGame's end: the space window put back, saving or given up (a load leaves it for the game loaded).
    private void Close()
    {
        Flash = null;
        if ((Screen.Saving || !Screen.Success) && _screenKept is URect kept)
            _c.Restore(kept);
        _screenKept = null;
    }

    private void Reload()
    {
        var (slots, autosaves) = _read();
        Screen.Reload(slots, autosaves);
        RedrawPickDisplay();
    }

    // ------------------------------------------------------------ the summary and the list

    private void RedrawPickDisplay()
    {
        _c.Stamp(PlayMenuSheet, _c.FrameCount(PlayMenuSheet) - 1, 0, 0);   // DrawBlankSavegameDisplay
        DrawSavegameSummary(Screen.Selected);
        DrawGameSelection();
    }

    private void DrawSaveLoad() =>
        _c.Stamp(PlayMenuSheet, _c.FrameCount(PlayMenuSheet) - 2 - (Screen.Saving ? 1 : 0), SummaryXOffs + 1, 0);

    /// <summary>DateToString: "MONTH DD·YYYY".</summary>
    public string DateString(int month, int day, int year) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{_gs(GameStrings.MonthsBase + month - 1)} {day:00}{CommText.MiddleDot}{year:0000}");

    private void DrawSavegameSummary(SaveSummary? s)
    {
        if (s is null)
        {   // an empty slot: the 'Empty Game' picture
            _c.Stamp(PlayMenuSheet, _c.FrameCount(PlayMenuSheet) - 4, 0, 0);
            return;
        }
        // The status area, drawn by sis.c's own functions in the window's middle, with the save's ship and fleet.
        var oldClip = _c.Status.Clip;
        _c.Status.Clip = new URect(UqmCanvas.SisOrgX + ((UqmCanvas.SisScreenWidth - UqmCanvas.StatusWidth) >> 1) + UqmCanvas.SafeX
            - 16 + SummaryXOffs, UqmCanvas.SisOrgY, UqmCanvas.StatusWidth, UqmCanvas.StatusHeight);
        var m = s.Modules;
        var fleet = s.Fleet.Select((race, i) => new HangarShip(i, _raceIndex(race), 0)).ToArray();
        _status.Ship = new SisState(m.Modules ?? Array.Empty<byte>(), m.Drives ?? Array.Empty<byte>(), m.Jets ?? Array.Empty<byte>(),
            s.Crew, s.Fuel, s.Landers, s.ResourceUnits, s.ElementMass, s.ShipName ?? Game.FlagshipName,
            s.CaptainName ?? Game.CommanderName, Game.BombState, 0, 0, 0, _ => 0, Fleet: fleet);
        string modeMessage = Game.Mode == StatusMessageMode.Date
            ? DateString(Game.Month, Game.Day, Game.Year)
            : Game.BombState < 2
                ? string.Create(CultureInfo.InvariantCulture, $"{s.ResourceUnits} {_gs(GameStrings.StatusBase + 1)}")
                : $"{_gs(GameStrings.StatusBase + 2)} {_gs(GameStrings.StatusBase + 1)}";
        _status.SummaryStatus(modeMessage, DateString(s.Month, s.Day, s.Year));
        _c.Status.Clip = oldClip;

        _c.SetContext(_c.Space);
        // The devices, four by four.
        for (int i = 0, y = 13; i < 4; ++i, y += 18)
            for (int j = 0, x = 140 + SummaryXOffs + SummarySideOffs; j < 4; ++j, x += 18)
                if (i * 4 + j < s.Devices.Count)
                    _c.Stamp(MiscDataSheet, 77 + s.Devices[i * 4 + j], x, y);
        _c.SetFont("starcon");
        int tx = 173 + SummaryXOffs + SummarySideOffs;
        if ((s.Flags & SaveSummary.AfterBombInstalled) != 0)
        {   // the bomb and the escape pod, and the resource units' NO LIMIT
            _c.Stamp(PlayMenuSheet, SummaryFrame, SummaryXOffs - SummarySideOffs + 6, 0);
            _c.Stamp(PlayMenuSheet, SummaryFrame + 1, SummaryXOffs + SummarySideOffs, 0);
        }
        else
        {
            DrawSavegameCargo(s);
            InitLander(s);
            _c.SetContext(_c.Space);
            _c.SetForeground(Amounts);
            _c.Text(tx, 102, TextAlign.Center, s.ResourceUnits.ToString(CultureInfo.InvariantCulture));
        }
        _c.SetForeground(Amounts);
        _c.Text(tx, 126, TextAlign.Center, ((ushort)s.Credits).ToString(CultureInfo.InvariantCulture));

        // Where it is.
        var place = _place(s);
        _c.SetFont("tiny");
        _c.SetForeground(Selected);
        string where = s.Activity switch
        {
            SaveActivity.Hyperspace => _gs(GameStrings.NavigationBase + 0),
            SaveActivity.QuasiSpace => _gs(GameStrings.NavigationBase + 1),
            _ => place.Cluster,
        };
        _c.Text(6, 139 + 6, TextAlign.Left, where);
        string at = s.Activity switch
        {
            SaveActivity.Starbase => _gs(GameStrings.StarbaseBase),
            SaveActivity.LastBattle => _gs(GameStrings.PlanetNumberBase + 32),
            SaveActivity.PlanetOrbit => place.PlanetName,
            _ => string.Create(CultureInfo.InvariantCulture,
                $"{(uint)place.X / 10:000}.{(uint)place.X % 10:0} : {(uint)place.Y / 10:000}.{(uint)place.Y % 10:0}"),
        };
        _c.Text(UqmCanvas.SisScreenWidth - 57 - 4 + (54 >> 1), 139 + 6, TextAlign.Center, at);
    }

    private void DrawSavegameCargo(SaveSummary s)
    {
        _c.SetContext(_c.Space);
        _c.SetFont("starcon");
        int frame = (4 << 1) + 3;   // (NUM_SCANDOT_TRANSITIONS << 1) + 3: the first element's icon
        int sx = 7 + SummaryXOffs - SummarySideOffs + 3, sy = ElementOrgY;
        int tx = 33 + SummaryXOffs - SummarySideOffs + 3, ty = ElementOrgY + 3;
        int i;
        for (i = 0; i < CargoColors.Length - 1; ++i)
        {
            if (i == (CargoColors.Length - 1) / 2)
            {
                sx += ElementSpacingX;
                sy = ElementOrgY;
                tx += ElementSpacingX;
                ty = ElementOrgY + 3;
            }
            _c.Stamp(MiscDataSheet, frame, sx, sy);
            frame += 5;
            sy += ElementSpacingY;
            _c.SetForeground(CargoColors[i]);
            int amount = i < s.ElementAmounts.Length ? s.ElementAmounts[i] : 0;
            _c.Text(tx, ty, TextAlign.Right, ((ushort)amount).ToString(CultureInfo.InvariantCulture));
            ty += ElementSpacingY;
        }
        // Bio data.
        _c.Stamp(MiscDataSheet, 68, 24 + SummaryXOffs - SummarySideOffs, 68);
        _c.SetForeground(CargoColors[i]);
        _c.Text(50 + SummaryXOffs, 68 + 3, TextAlign.Right, ((ushort)s.BioData).ToString(CultureInfo.InvariantCulture));
    }

    // lander.c's InitLander (LanderFlags | OVERRIDE_LANDER_FLAGS), in the radar's box moved beside the cargo.
    private void InitLander(SaveSummary s)
    {
        _c.SetContext(_c.OffScreen);
        _c.SetClipRect(new URect(UqmCanvas.SisOrgX + 10 + SummaryXOffs - SummarySideOffs, UqmCanvas.SisOrgY + 84,
            UqmCanvas.RadarWidth, UqmCanvas.RadarHeight));
        _c.SetForeground(Black);
        _c.FillRect(new URect(0, 0, UqmCanvas.RadarWidth, UqmCanvas.RadarHeight));
        int flags = s.Flags;
        int powered = FullCircleFacing << 1;
        _c.Stamp(LanderSheet, powered, 0, 0);   // the lander, powered down
        _c.Stamp(LanderSheet, powered + 1, 0, 0);
        if ((flags & (1 << 4)) != 0)
            _c.Stamp(LanderSheet, 57, 0, 0);   // the speed upgrade
        else
        {
            _c.Stamp(LanderSheet, powered + 3, 0, 0);
            _c.Stamp(LanderSheet, powered + 4, 0, 0);
        }
        int shift = 0;
        if ((flags & (1 << 5)) != 0)
        {   // the cargo upgrade
            shift = 1;
            _c.Stamp(LanderSheet, 59, 0, 0);
        }
        _c.Stamp(LanderSheet, (flags & (1 << 6)) != 0 ? 58 : powered + 2, 0, 0);   // the shot, upgraded or not
        var m = s.Modules.Modules ?? Array.Empty<byte>();
        int free = m.Count(b => b == ShipModules.StorageBay) * ShipHold.StorageBayCapacity - s.ElementMass;
        if (free < (MaxScrounged << shift))
        {
            _c.SetForeground(Black);
            _c.FillRect(new URect(1, 0, 4, MaxScrounged - (free >> shift) + 1));
        }
        // The shields, frames 37 to 40: earthquake, biological, lightning, lava (the flags' bits by planets.h's disasters).
        int[] shieldBits = { 1 << 1, 1 << 0, 1 << 2, 1 << 3 };
        for (int i = 0; i < 4; ++i)
            if ((flags & shieldBits[i]) != 0)
                _c.Stamp(LanderSheet, 37 + i, 0, 0);
        _c.SetClipRect(null);
    }

    /// <summary>What an autosave's row says after its date, where a slot saved without a name has UQM's "Saved Game".</summary>
    public const string AutosaveName = "Autosave";

    private void DrawGameSelection()
    {
        _c.SetFont("tiny");
        _c.SetForeground(Black);
        _c.FillRect(new URect(1, 160, 240, 65));
        int autosaves = Screen.Autosaves.Count;
        int sel = SaveCursor.Row(Screen.Cursor, autosaves);
        int first = sel - sel % SavesPerPage;
        for (int i = 0, row = first; i < SavesPerPage && row < autosaves + SaveSlots.SlotCount; ++i, ++row)
        {
            var pick = SaveCursor.At(row, autosaves);
            var desc = Screen.At(pick);
            _c.SetForeground(row == sel ? Selected : Unselected);
            var r = new URect(8, 160 + i * 13, 15, 11);
            _c.Outline(r);
            _c.Text(r.X + 3, r.Y + 8, TextAlign.Left,
                pick.Autosave ? string.Create(CultureInfo.InvariantCulture, $"A{pick.Index + 1}") : pick.Index.ToString("00", CultureInfo.InvariantCulture));
            r = new URect(30 + UqmCanvas.SafeX, r.Y, 204 - UqmCanvas.SafeX, 11);
            _c.Outline(r);
            _c.Text(r.X + 3, r.Y + 8, TextAlign.Left, desc is null
                ? _gs(GameStrings.SavegameBase + 3)   // Empty Slot
                : $"{DateString(desc.Month, desc.Day, desc.Year)}: {(desc.Name.Length > 0 ? desc.Name : pick.Autosave ? AutosaveName : _gs(GameStrings.SavegameBase + 4))}");
        }
    }

    // ------------------------------------------------------------ naming

    private static URect NameBox(int slot) => new(30 + UqmCanvas.SafeX, 160 + slot % SavesPerPage * 13, 204 - UqmCanvas.SafeX, 11);

    /// <summary>
    /// DrawSaveNameString: the slot's line with the game's date and the
    /// name, as it stays or as it's typed (on the box's colour, the cursor
    /// at <paramref name="cursor"/> after the date, a block over a character
    /// with the joystick alphabet's last change); a name being typed that
    /// would be wider than its box is refused, nothing drawn (false).
    /// </summary>
    private bool DrawSaveName(string name, int cursor, bool edit, bool joystick)
    {
        string dateStr = DateString(Game.Month, Game.Day, Game.Year) + ": ";
        string full = dateStr + name;
        int slot = Screen.Cursor.Index;
        _c.SetForeground(Selected);
        var r = new URect(8, 160 + slot % SavesPerPage * 13, 15, 11);
        _c.Outline(r);
        r = NameBox(slot);
        _c.Outline(r);
        _c.SetFont("tiny");
        int bx = r.X + 3, by = r.Y + 8;
        if (!edit)
        {
            _c.SetForeground(Black);
            _c.FillRect(r);
            _c.SetForeground(CaptainNameText);
            _c.Text(bx, by, TextAlign.Left, full);
            return true;
        }
        var (_, width, _, _, count, deltas) = _font("tiny").TextRectDeltas(full);
        if (width + 2 >= r.W)
            return false;   // it wouldn't fit its box when drawn later: refused
        _c.SetForeground(Selected);
        _c.FillRect(r);
        // FullCursorPos: the cursor's place in the whole line, strlen counting the date's bytes (its middle dot two).
        int full_cursor = cursor + Encoding.UTF8.GetByteCount(dateStr) - 1;
        int x = bx, k = 0;
        for (int i = full_cursor; i > 0; --i)
            x += Delta(deltas, k++);
        if (full_cursor < count)
            --x;
        int w = 1;
        if (joystick && full_cursor != count)
            w = full_cursor + 1 == count ? Delta(deltas, k) + 2 : Delta(deltas, k) + 1;
        _c.SetForeground(Black);
        _c.FillRect(new URect(x, r.Y, w, r.H));
        _c.SetForeground(Unselected);
        _c.Text(bx, by, TextAlign.Left, full, count);
        return true;
    }

    // A character's advance from TextRect's deltas (past the text's end, none).
    private static int Delta(byte[] deltas, int i) => i < deltas.Length ? deltas[i] : 0;

    // ------------------------------------------------------------ the messages

    // ConfirmSaveLoad: "Saving . . ." (its rectangle kept first, returned) or "Loading . . ." in a box at the window's middle.
    internal static URect? ConfirmSaveLoad(UqmCanvas c, Func<int, string> gameString, Func<string, UqmFont> font, bool saving)
    {
        c.SetFont("starcon");
        var clip = c.ClipRect;
        int bx = clip.W >> 1, by = (clip.H >> 1) + 3;
        string text = gameString(GameStrings.SavegameBase + (saving ? 0 : 1));
        var layout = font("starcon").Layout(text, bx, by, TextAlign.Center);
        var r = new URect(layout.X - 4, layout.Y - 4, layout.Width + 8, layout.Height + 8);
        URect? kept = saving ? c.SaveRect(r) : null;
        c.StarConBox(r, 2, BoxLight, BoxDark, true, BoxInside);
        c.SetForeground(BoxText);
        c.Text(bx, by, TextAlign.Center, text, layout.CharCount);   // the count TextRect left
        return kept;
    }

    // SaveProblemMessage: "Unable to save game!" in a box at the window's middle, its rectangle kept first.
    internal static URect SaveProblem(UqmCanvas c, Func<int, string> gameString, Func<string, UqmFont> font)
    {
        c.SetFont("starcon");
        string text = gameString(GameStrings.SavegameBase + 2);
        var t = font("starcon").Layout(text, 0, 0, TextAlign.Center);
        int bx = ((UqmCanvas.SisScreenWidth >> 1) - (t.Width >> 1)) - t.X;
        int by = ((UqmCanvas.SisScreenHeight >> 1) - (t.Height >> 1)) - t.Y;
        var r = new URect(t.X + bx - 4, t.Y + by - 4, t.Width + 8, t.Height + 8);
        var kept = c.SaveRect(r);
        c.StarConBox(r, 2, BoxLight, BoxDark, true, BoxInside);
        c.SetForeground(BoxText);
        c.Text(bx, by, TextAlign.Center, text);
        return kept;
    }
}
