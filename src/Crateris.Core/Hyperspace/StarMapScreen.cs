// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/planets/pstarmap.c StarMap,
// DoMoveCursor, ZoomStarMap, UpdateCursorLocation, UpdateCursorInfo,
// UpdateFuelRequirement, the display-to-universe maps, DoStarSearch and its
// callbacks, SortStarsOnName, SplitStarName, FindNextStarIndex and
// MatchNextStar, flashCurrentLocation's timing and colour, and where
// DrawStarMap, DrawCursor and EraseCursor are called; src/uqm/starmap.c
// FindStar; src/uqm/sis.c DrawHyperCoords and DrawSISMessageEx's width
// check; getchar.c DoTextEntry's frame),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and
// the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Session;
using Crateris.Core.Uqm;
using Crateris.Core.World;

namespace Crateris.Core.Hyperspace;

/// <summary>DrawSISMessageEx's flags (sis.h's DSME_*): the search's flashing box set or cleared, the cursor drawn as a block.</summary>
[Flags]
public enum SisMessageFlags
{
    None = 0,
    /// <summary>DSME_SETFR: the message box flashes (the search waiting, or its match whole).</summary>
    SetFlash = 1,
    /// <summary>DSME_CLEARFR: the box stops flashing (the text being typed).</summary>
    ClearFlash = 2,
    /// <summary>DSME_BLOCKCUR: the text cursor drawn as a block (the joystick alphabet's).</summary>
    BlockCursor = 4,
}

/// <summary>
/// What the map last put in the SIS message box (DrawSISMessageEx): the
/// text, and in the editing state (the search) the text cursor's place and
/// where the matched part ends (characters; -1 none); both -1, the text is
/// centred as a message.
/// </summary>
public sealed record SisMessage(string Text, int CursorPos, int ExPos, SisMessageFlags Flags);

/// <summary>What a drawing the star map asks for is (<see cref="StarMapDraw"/>).</summary>
public enum StarMapDrawKind
{
    /// <summary>
    /// DrawStarMap (0, NULL) and the cursor on it: the whole map (the fuel
    /// circle, the grid, the spheres, the stars, the portal, the autopilot's
    /// line), the space window kept as the extra screen (LoadIntoExtraScreen),
    /// then the cursor drawn at (<see cref="StarMapDraw.X"/>, <see cref="StarMapDraw.Y"/>).
    /// The opening's (StarMap's <c>DrawStarMap (0, (RECT*)-1)</c> and its own
    /// LoadIntoExtraScreen and DrawCursor) draws the same.
    /// </summary>
    Map,

    /// <summary>
    /// The cursor moved within the display (UpdateCursorLocation): EraseCursor
    /// at (<see cref="StarMapDraw.FromX"/>, <see cref="StarMapDraw.FromY"/>), the
    /// extra screen put back over the cursor's frame there (RepairBackRect), then
    /// DrawCursor at (<see cref="StarMapDraw.X"/>, <see cref="StarMapDraw.Y"/>).
    /// </summary>
    Cursor,

    /// <summary>
    /// flashCurrentLocation's draw: the ship's place, (<see cref="StarMapDraw.X"/>,
    /// <see cref="StarMapDraw.Y"/>), filled in the grey of <see cref="StarMapDraw.Level"/>
    /// (MAKE_RGB15 (c, c, c)).
    /// </summary>
    Flash,
}

/// <summary>
/// A drawing the star map asks for (stage 6b item 5), with the map as it
/// stood at that moment of the frame: its zoom and origin, the autopilot
/// (null none), the ship's place (universe units), the fuel on board
/// (<see cref="Fuel"/>, hundredths of a unit: the fuel circle's radius)
/// and whether the Arilou's portal is open (<see cref="Portal"/>);
/// X and Y are display points of the map (the space window's pixels, as
/// UNIVERSE_TO_DISPX and UNIVERSE_TO_DISPY give them). The drawing
/// (Presentation's StarMapDrawing) draws them in order as UQM's calls do.
/// </summary>
public readonly record struct StarMapDraw(StarMapDrawKind Kind, int Zoom, (short X, short Y) Origin,
    (short X, short Y)? Autopilot, (short X, short Y) Ship, short X, short Y, short FromX = 0, short FromY = 0, int Level = 0,
    long Fuel = 0, bool Portal = false);

/// <summary>What a frame of the star map did (flags).</summary>
[Flags]
public enum StarMapStep
{
    None = 0,
    /// <summary>The map was still waiting (its last frame's pause, a zoom's or the search's): the frame did nothing but take the keys.</summary>
    Asleep = 1,
    /// <summary>Enter: the autopilot set to the cursor (<see cref="StarMapScreen.Autopilot"/>), for the host to be told.</summary>
    AutopilotSet = 2,
    /// <summary>The map closed (Cancel, or <see cref="StarMapScreen.Close"/>).</summary>
    Closed = 4,
}

/// <summary>
/// The star map's model (stage 6b item 3): UQM's map, pstarmap.c's StarMap,
/// without its drawing. The cursor moves a display pixel at a time with the
/// menus' gestalt repeat (an accelerating repeat shared by every key),
/// snaps to the biggest star under it (or the Arilou's portal while it's
/// open), and the readout gives the star's name (GetClusterName) in the
/// message box, the cursor's universe place in the title box and the fuel
/// the trip needs in the status line; PageUp and PageDown zoom in and out
/// (five levels, centred on the cursor), the map re-centres on the cursor
/// when it leaves the screen; Enter sets the autopilot to the cursor;
/// '/' or F6 searches the stars by name (not in QuasiSpace), Tab going to
/// the next match; Escape (or Space) closes the map, an autopilot set to
/// the ship's own place cleared.
/// <para>
/// Driven by keys (<see cref="Input"/>'s <see cref="MenuInput.KeyDown"/>,
/// <see cref="MenuInput.KeyUp"/> and <see cref="MenuInput.Type"/> as they
/// come) and frames (<see cref="Step"/> with the time in UQM's ticks): each
/// frame is one of UQM's input loop's turns, unless the map is still
/// pausing (<see cref="WakeAt"/>: a sixtieth of a second after a move, an
/// eighth after a zoom, a thirtieth each frame of the search). The spheres'
/// walk as the map opens is item 4's (<see cref="SphereWalk"/>). UQM pauses
/// the world while the map is open; the port's runs on (co-op rule 9), so
/// <see cref="ShipPlace"/> follows the ship.
/// </para>
/// <para>
/// What each call draws (item 5) is <see cref="Draws"/>: the whole map
/// where UQM's DrawStarMap (0, ...) comes (the opening, a zoom, Enter, the
/// cursor leaving the display), the cursor moved within it, and the ship's
/// flashing place (flashCurrentLocation, a sixteenth of a second apart,
/// its grey stepping up and down by 2 between 0 and 26 across openings as
/// UQM's statics do), each with the map as it was then; the drawing
/// (Presentation's StarMapDrawing) turns them into UQM's calls. Since the
/// world runs on, the whole map is drawn again, and the flash put back at
/// once, at a turn where what the map draws from the ship
/// (<see cref="ShipPlace"/>'s pixel, <see cref="Fuel"/>'s circle,
/// <see cref="Autopilot"/>'s line) or the Arilou's portal
/// (<see cref="PortalOpen"/>) has changed since it was last drawn;
/// UQM's never does, its world stopped.
/// </para>
/// </summary>
public sealed class StarMapScreen
{
    /// <summary>SIS_SCREEN_WIDTH, SIS_SCREEN_HEIGHT: the map's display (the space window inside its frame).</summary>
    public const int SisScreenWidth = Units.SpaceWidth - 14, SisScreenHeight = Units.SpaceHeight - 13;

    /// <summary>MAX_ZOOM_SHIFT: the closest zoom (each level twice the last).</summary>
    public const int MaxZoomShift = 4;

    /// <summary>DrawStarMap's cap on the fuel circle's diameter (MAX_X_UNIVERSE * 4, universe units).</summary>
    public const long MaxFuelDiameter = Units.MaxXUniverse * 4;

    /// <summary>The middle of the universe: the map's origin at the farthest zoom.</summary>
    public const short CenterX = Units.MaxXUniverse >> 1, CenterY = Units.MaxYUniverse >> 1;

    private const int MapFitX = (Units.MaxXUniverse + 1) / SisScreenWidth + 1;
    private const int MinAccelDelay = MenuInput.OneSecond / 60, MaxAccelDelay = MenuInput.OneSecond / 8,
        StepAccelDelay = MenuInput.OneSecond / 120;
    private const int ZoomPause = MenuInput.OneSecond / 8, SearchFramePause = MenuInput.OneSecond / 30;
    private const int FlashPause = MenuInput.OneSecond / 16, FlashTop = 0x1A;
    private const int FuelTankScale = 100;

    /// <summary>STAR_SEARCH_BUFSIZE: the search text's bytes, its NUL among them.</summary>
    public const int SearchSize = 256;

    /// <summary>The Arilou portal's name (STAR_STRING_BASE + 132).</summary>
    public const int PortalNameString = GameStrings.StarBase + 132;

    /// <summary>NAVIGATION_STRING_BASE + 4: the fuel line's word ("Fuel:").</summary>
    public const int FuelString = GameStrings.NavigationBase + 4;

    private const MenuKeys Arrows = MenuKeys.Up | MenuKeys.Down | MenuKeys.Left | MenuKeys.Right;

    private readonly StarMap _stars;
    private readonly Names _names;
    private readonly JoystickAlphabet? _joystick;
    private readonly Func<string, bool>? _messageFits;
    private readonly List<MenuSound> _sounds = new();
    private readonly List<StarMapDraw> _draws = new();
    private int[]? _sorted;
    // flashCurrentLocation's statics (c, val, NextTime): kept from one opening to the next, as UQM's are.
    private int _flashLevel, _flashStep = -2;
    private long _flashNext;
    private bool _flashed;   // a flash drawn since the map last opened
    // What the last whole map drew from the live state (LiveLook).
    private (short ShipX, short ShipY, short FuelW, short FuelH, (short X, short Y)? Autopilot, bool Portal) _drawnLook;
    private long _clock;
    private bool _initialized, _abort;
    private string _lastBuf = "";
    private Search? _search;

    /// <param name="stars">The stars (hyperspace's, with QuasiSpace's).</param>
    /// <param name="names">The game strings: the stars' names, the portal's, the fuel line's word.</param>
    /// <param name="joystick">The joystick alphabet the search's text entry steps through (none: Up and Down do nothing).</param>
    /// <param name="messageFits">
    /// Whether a text fits the message box in the editing state (DrawSISMessageEx:
    /// the tiny font's width, from 3 pixels in, with 2 to spare); a search text that
    /// matches nothing and doesn't fit is refused. None: every text fits.
    /// </param>
    public StarMapScreen(StarMap stars, Names names, JoystickAlphabet? joystick, Func<string, bool>? messageFits = null)
    {
        _stars = stars;
        _names = names;
        _joystick = joystick;
        _messageFits = messageFits;
    }

    /// <summary>The keys and the text typed, given as they come (the map's own input, as UQM's).</summary>
    public MenuInput Input { get; } = new();

    public bool IsOpen { get; private set; }

    /// <summary>The star search is on (its text in <see cref="SearchEntry"/>).</summary>
    public bool Searching => _search is not null;

    /// <summary>The search's text entry while it's on.</summary>
    public TextEntry? SearchEntry => _search?.Entry;

    /// <summary>The map is QuasiSpace's (ARILOU_SPACE_SIDE above 1): its 16 stars, no search, no fuel needed.</summary>
    public bool QuasiSpace { get; private set; }

    /// <summary>
    /// The Arilou's portal is open (ARILOU_SPACE): drawn on the map, and the
    /// cursor snaps to it and names it. Set by <see cref="Open"/>; the port's
    /// world runs on while the map is open (the portal opens on the 17th of
    /// the month and closes three days later), so the view keeps it current:
    /// the map is drawn again at the next turn if it changes, and the
    /// readout (the snap and the name) follows at the cursor's next move, as
    /// UQM's UpdateCursorInfo runs (reading (hp)).
    /// </summary>
    public bool PortalOpen { get; set; }

    /// <summary>zoomLevel: 0 (the whole universe) to <see cref="MaxZoomShift"/>.</summary>
    public int Zoom { get; private set; }

    /// <summary>mapOrigin: the universe point at the display's middle.</summary>
    public (short X, short Y) Origin { get; private set; }

    /// <summary>cursorLoc: the cursor's universe point.</summary>
    public (short X, short Y) Cursor { get; private set; }

    /// <summary>
    /// The autopilot as the map has it (GLOBAL (autopilot)): the ship's at
    /// opening, the cursor's at Enter; cleared at closing if it's the ship's
    /// own place. The host has the ship's (co-op rule 10), which flies
    /// while the map is open: the view may set it meanwhile (the host's
    /// clear), and the map is drawn again at the next turn if its line
    /// changes.
    /// </summary>
    public (short X, short Y)? Autopilot { get; set; }

    /// <summary>
    /// The ship's universe place: in a system, its star's (UQM's
    /// CurStarDescPtr), else the ship's own. The fuel line, the closing's
    /// clear and its coordinates use it as they come; the port's world runs
    /// on while the map is open, so the view keeps it current, and the map
    /// is drawn again at the next turn if the ship's pixel moved (the fuel
    /// circle's middle, the autopilot line's start, the flashing place).
    /// </summary>
    public (short X, short Y) ShipPlace { get; set; }

    /// <summary>
    /// GLOBAL_SIS (FuelOnBoard): the ship's fuel, in hundredths of a unit
    /// (the fuel circle's radius in universe units). Set before
    /// <see cref="Open"/> and kept current by the view, as fuel burns in
    /// hyperspace or is given while the map is open: the map is drawn again at the next
    /// turn if the circle's size on the display changes.
    /// </summary>
    public long Fuel { get; set; }

    /// <summary>The title box's words (DrawHyperCoords: "XXX.X : YYY.Y"), or null for none drawn since the map opened.</summary>
    public string? Title { get; private set; }

    /// <summary>The message box's words, or null for the flight's own (none drawn since the map opened, or drawn back as it closed).</summary>
    public SisMessage? Message { get; private set; }

    /// <summary>
    /// Whether the message box's highlight flashes (SetFlashRect on the
    /// message box: the search's DSME_SETFR sets it, DSME_CLEARFR stops it,
    /// even for a text refused), as the model's message calls left it; off
    /// as the map opens and closes.
    /// </summary>
    public bool MessageFlashing { get; private set; }

    /// <summary>The status line's words (the fuel needed), or null for the flight's own.</summary>
    public string? Status { get; private set; }

    /// <summary>The time (ticks) the map waits until: a frame before it does nothing.</summary>
    public long WakeAt => _clock;

    /// <summary>
    /// The others on the map (co-op rule 11, stage 6b item 7): the other
    /// players, wrecks, containers and battle markers in the map's space,
    /// each at its universe place as it is now (<see cref="StarMapTargets"/>),
    /// kept current by the view. Tab outside the search moves the cursor to
    /// the next of them (<see cref="Chosen"/>), the port's own (UQM's map
    /// does nothing with Tab outside the search but wait a sixtieth of a
    /// second, as the moves do).
    /// </summary>
    public IReadOnlyList<StarMapTarget> Targets { get; set; } = Array.Empty<StarMapTarget>();

    /// <summary>
    /// The target the cursor is on (Tab's choice), or null: the cursor
    /// follows it each turn while it moves, the message box giving its
    /// label and the title box its place, so Enter sets the autopilot to its
    /// place at that moment (question 18); a move of the cursor, the search,
    /// or the target leaving <see cref="Targets"/> lets it go.
    /// </summary>
    public StarMapTarget? Chosen { get; private set; }

    /// <summary>The menu sounds the last call played, in order.</summary>
    public IReadOnlyList<MenuSound> Sounds => _sounds;

    /// <summary>
    /// What the last call (<see cref="Open"/>, <see cref="Step"/> or
    /// <see cref="Close"/>) drew, in order (UQM's DrawStarMap, cursor and
    /// flashCurrentLocation calls). <see cref="Open"/>'s is the opening's map,
    /// which UQM draws once the spheres' walk (<see cref="SphereWalk"/>, drawn
    /// a redraw a frame) is over.
    /// </summary>
    public IReadOnlyList<StarMapDraw> Draws => _draws;

    /// <summary>
    /// The map opens (StarMap up to its input loop) at <paramref name="now"/>:
    /// the farthest zoom, centred; the cursor on the autopilot if one is set,
    /// else on the ship; the keys flushed (UpdateMap's, outside QuasiSpace);
    /// the gestalt repeat. The readout comes with the first frame.
    /// </summary>
    public void Open(long now, (short X, short Y) shipPlace, (short X, short Y)? autopilot, bool quasiSpace, bool portalOpen)
    {
        if (IsOpen)
            throw new InvalidOperationException("the star map is open already");
        _sounds.Clear();
        _draws.Clear();
        _clock = Math.Max(_clock, now);
        IsOpen = true;
        _initialized = false;
        _flashed = false;
        _abort = false;
        _search = null;
        Chosen = null;
        Zoom = 0;
        Origin = (CenterX, CenterY);
        ShipPlace = shipPlace;
        Autopilot = autopilot;
        Cursor = autopilot ?? shipPlace;
        QuasiSpace = quasiSpace;
        PortalOpen = portalOpen;
        Title = null;
        Message = null;
        Status = null;
        MessageFlashing = false;
        if (!quasiSpace)
            Input.Flush();
        Input.SetMenuSounds(MenuKeys.None, MenuKeys.None);
        Input.SetRepeat(MinAccelDelay, MaxAccelDelay, StepAccelDelay, true, _clock);
        DrawMap();   // StarMap's DrawStarMap (0, (RECT*)-1), its LoadIntoExtraScreen and DrawCursor
    }

    /// <summary>
    /// The spheres' walk that ran between <see cref="Open"/> and the first
    /// turn has ended at <paramref name="now"/> (stage 6b item 7): the
    /// map's repeat starts over then, as UQM's StarMap sets it after
    /// UpdateMap (pstarmap.c:1615-1616). The keys stay as the walk left
    /// them (UpdateMap flushed them as it started, <see cref="Open"/>'s
    /// flush).
    /// </summary>
    public void WalkEnded(long now)
    {
        if (IsOpen && !_initialized)
            Input.SetRepeat(MinAccelDelay, MaxAccelDelay, StepAccelDelay, true, Math.Max(_clock, now));
    }

    /// <summary>
    /// A frame at <paramref name="now"/> (ticks, never going back): one turn
    /// of the map's input loop with the keys as they stand, unless the map is
    /// still pausing (<see cref="StarMapStep.Asleep"/>).
    /// </summary>
    public StarMapStep Step(long now)
    {
        _sounds.Clear();
        _draws.Clear();
        if (!IsOpen)
            return StarMapStep.None;
        if (now < _clock)
            return StarMapStep.Asleep;
        _clock = now;
        return Turn();
    }

    /// <summary>
    /// The map closes at once (CHECK_ABORT: the ship has left flight, co-op
    /// rule 9): a search given up (the cursor back where it started), then
    /// the closing as Escape's.
    /// </summary>
    public StarMapStep Close(long now)
    {
        _sounds.Clear();
        _draws.Clear();
        if (!IsOpen)
            return StarMapStep.None;
        _clock = Math.Max(_clock, now);
        _abort = true;
        var step = StarMapStep.None;
        while (IsOpen)
            step |= Turn();
        _abort = false;
        return step;
    }

    // One turn of DoInput's loop: the keys, the screen's sound for them, then the screen.
    private StarMapStep Turn()
    {
        Input.Update(_clock);
        if (Input.FrameSound() is MenuSound sound)
            _sounds.Add(sound);
        if (_search is not { } search)
            return MapTurn();
        if (SearchTurn(search))
            return StarMapStep.None;
        // The text entry is over: its DoInput's flush, ExitCharacterMode, then
        // DoStarSearch's end and DoMoveCursor's after it.
        Input.Flush();
        Input.ExitCharacterMode();
        DrawMessage(search.Entry.Text, -1, -1, SisMessageFlags.ClearFlash);
        _search = null;
        if (!search.Success)
            UpdateCursorLocation(0, 0, search.OldCursor);
        _lastBuf = "  <random garbage>  ";   // so the readout is drawn whatever it was
        UpdateCursorInfo();
        UpdateFuelRequirement();
        Input.SetRepeat(MinAccelDelay, MaxAccelDelay, StepAccelDelay, true, _clock);
        Input.SetMenuSounds(MenuKeys.None, MenuKeys.None);
        FlashCurrentLocation();
        return _abort ? Finish() : StarMapStep.None;
    }

    // DoMoveCursor.
    private StarMapStep MapTurn()
    {
        long timeIn = _clock;
        if (!_initialized)
        {
            _initialized = true;
            FlashCurrentLocation();
            _lastBuf = "";
            UpdateCursorInfo();
            UpdateFuelRequirement();
            return StarMapStep.None;   // even when aborting: the next turn closes
        }
        FollowChosen();
        var step = StarMapStep.None;
        if (Input.IsPulsed(MenuKeys.Cancel))
            return Finish();
        if (Input.IsPulsed(MenuKeys.Select))
        {
            Autopilot = Cursor;
            step |= StarMapStep.AutopilotSet;
            DrawMap();
        }
        else if (Input.IsPulsed(MenuKeys.Search))
        {
            if (!QuasiSpace)
            {
                Chosen = null;
                StartSearch();
                return step;   // DoMoveCursor goes on when the search ends (Turn)
            }
            _sounds.Add(MenuSound.Failure);   // no search in QuasiSpace
        }
        else
        {
            int zoom = Input.IsPulsed(MenuKeys.ZoomIn) ? 1 : Input.IsPulsed(MenuKeys.ZoomOut) ? -1 : 0;
            ZoomStarMap(zoom);
            int sx = 0, sy = 0;
            if (Input.IsPulsed(MenuKeys.Left))
                sx = -1;
            if (Input.IsPulsed(MenuKeys.Right))
                sx = 1;
            if (Input.IsPulsed(MenuKeys.Up))
                sy = -1;
            if (Input.IsPulsed(MenuKeys.Down))
                sy = 1;
            if (sx != 0 || sy != 0)
            {
                Chosen = null;
                UpdateCursorLocation(sx, sy, null);
                UpdateCursorInfo();
                UpdateFuelRequirement();
            }
            else if (Input.IsPulsed(MenuKeys.Next) && Targets.Count > 0)
                ChooseNext();   // the port's: the next of the others on the map (co-op rule 11)
            _clock = Math.Max(_clock, timeIn + MinAccelDelay);   // SleepThreadUntil
        }
        FlashCurrentLocation();
        return _abort ? step | Finish() : step;
    }

    // StarMap after its input loop.
    private StarMapStep Finish()
    {
        Input.SetMenuSounds(Arrows, MenuKeys.Select);
        Input.SetDefaultRepeat(_clock);
        Title = Coordinates(ShipPlace);
        Message = null;
        Status = null;
        MessageFlashing = false;   // the search ended with DSME_CLEARFR; an abort's activity end clears it (starcon.c:288)
        if (Autopilot == ShipPlace)
            Autopilot = null;
        _search = null;
        Chosen = null;
        IsOpen = false;
        return StarMapStep.Closed;
    }

    private void ZoomStarMap(int dir)
    {
        if (dir > 0)
        {
            if (Zoom < MaxZoomShift)
            {
                ++Zoom;
                Origin = Cursor;
                DrawMap();
                _clock += ZoomPause;
            }
        }
        else if (dir < 0)
        {
            if (Zoom > 0)
            {
                Origin = Zoom > 1 ? Cursor : (CenterX, CenterY);
                --Zoom;
                DrawMap();
                _clock += ZoomPause;
            }
        }
    }

    // signedDivWithError: rounded to the nearest, halves away from zero.
    private static long SignedDivWithError(long val, long divisor)
    {
        bool invert = val < 0;
        if (invert)
            val = -val;
        val = (val + (divisor >> 1)) / divisor;
        return invert ? -val : val;
    }

    /// <summary>UNIVERSE_TO_DISPX: a universe x's display column at the zoom and origin.</summary>
    public short UniverseToDisplayX(long ux) => UniverseToDisplayX(ux, Zoom, Origin.X);

    /// <summary>UNIVERSE_TO_DISPY: a universe y's display row (y grows upwards in the universe, down on the display).</summary>
    public short UniverseToDisplayY(long uy) => UniverseToDisplayY(uy, Zoom, Origin.Y);

    /// <summary>UNIVERSE_TO_DISPX at a given zoom and origin's x.</summary>
    public static short UniverseToDisplayX(long ux, int zoom, short originX) =>
        (short)(SignedDivWithError(((ux - originX) << zoom) * SisScreenWidth, Units.MaxXUniverse + MapFitX)
            + ((SisScreenWidth - 1) >> 1));

    /// <summary>UNIVERSE_TO_DISPY at a given zoom and origin's y.</summary>
    public static short UniverseToDisplayY(long uy, int zoom, short originY) =>
        (short)(SignedDivWithError(((originY - uy) << zoom) * SisScreenHeight, Units.MaxYUniverse + 2)
            + ((SisScreenHeight - 1) >> 1));

    /// <summary>DISP_TO_UNIVERSEX: a display column's universe x (truncated, not clamped).</summary>
    public short DisplayToUniverseX(short dx) =>
        (short)(((long)(dx - ((SisScreenWidth - 1) >> 1)) * (Units.MaxXUniverse + MapFitX) >> Zoom)
            / SisScreenWidth + Origin.X);

    /// <summary>DISP_TO_UNIVERSEY: a display row's universe y (truncated, not clamped).</summary>
    public short DisplayToUniverseY(short dy) =>
        (short)(((long)(((SisScreenHeight - 1) >> 1) - dy) * (Units.MaxYUniverse + 2) >> Zoom)
            / SisScreenHeight + Origin.Y);

    private static bool OffScreen(int x, int y) => x < 0 || y < 0 || x >= SisScreenWidth || y >= SisScreenHeight;

    private void UpdateCursorLocation(int sx, int sy, (short X, short Y)? newPoint)
    {
        short ptX = UniverseToDisplayX(Cursor.X), ptY = UniverseToDisplayY(Cursor.Y);
        short sX, sY;
        if (newPoint is { } p)
        {   // absolute move
            sx = sy = 0;
            sX = UniverseToDisplayX(p.X);
            sY = UniverseToDisplayY(p.Y);
            Cursor = p;
        }
        else
        {   // a step
            sX = (short)(ptX + sx);
            sY = (short)(ptY + sy);
        }
        if (sx != 0)
        {
            short x = (short)(DisplayToUniverseX(sX) - sx);
            while (UniverseToDisplayX(x) == ptX)
                x = (short)(x + sx);
            x = Math.Clamp(x, (short)0, (short)Units.MaxXUniverse);
            Cursor = (x, Cursor.Y);
            sX = UniverseToDisplayX(x);
        }
        if (sy != 0)
        {
            short y = (short)(DisplayToUniverseY(sY) + sy);
            while (UniverseToDisplayY(y) == ptY)
                y = (short)(y - sy);
            y = Math.Clamp(y, (short)0, (short)Units.MaxYUniverse);
            Cursor = (Cursor.X, y);
            sY = UniverseToDisplayY(y);
        }
        if (OffScreen(sX, sY))
        {
            Origin = Cursor;   // re-centred on the cursor
            DrawMap();
        }
        else
            _draws.Add(Draw(StarMapDrawKind.Cursor, sX, sY) with { FromX = ptX, FromY = ptY });   // EraseCursor, DrawCursor
    }

    private StarMapDraw Draw(StarMapDrawKind kind, short x, short y) =>
        new(kind, Zoom, Origin, Autopilot, ShipPlace, x, y, Fuel: Fuel, Portal: PortalOpen);

    // DrawStarMap (0, NULL): the whole map, then the cursor where it is now.
    private void DrawMap()
    {
        _draws.Add(Draw(StarMapDrawKind.Map, UniverseToDisplayX(Cursor.X), UniverseToDisplayY(Cursor.Y)));
        _drawnLook = LiveLook();
    }

    // What DrawStarMap draws from the live state at the zoom and origin now: the ship's pixel (the fuel circle's
    // middle, the autopilot line's start, the flash), the fuel circle's size (none: -1; its diameter capped at four
    // universes, none in QuasiSpace), the autopilot line's end and the portal.
    private (short, short, short, short, (short X, short Y)?, bool) LiveLook()
    {
        short fw = -1, fh = -1;
        long diameter;
        if (!QuasiSpace && (diameter = Fuel << 1) != 0)
        {
            if (diameter > MaxFuelDiameter)
                diameter = MaxFuelDiameter;
            fw = (short)(UniverseToDisplayX(diameter) - UniverseToDisplayX(0));
            fh = (short)(UniverseToDisplayY(diameter) - UniverseToDisplayY(0));
        }
        (short X, short Y)? line = Autopilot is { } a ? (UniverseToDisplayX(a.X), UniverseToDisplayY(a.Y)) : null;
        return (UniverseToDisplayX(ShipPlace.X), UniverseToDisplayY(ShipPlace.Y), fw, fh, line, PortalOpen);
    }

    // flashCurrentLocation: every sixteenth of a second, the ship's place a grey a step lighter or darker
    // (2 a step, turning at 0 and 26). UQM's flashes the place the map opened at; the port's the ship's place
    // now, which follows the ship as the world runs on (co-op rule 9). First, if what the map draws from the
    // ship, its fuel, the autopilot or the portal has changed since it was drawn, the whole map again (which takes
    // the old flash, circle, line and portal away) and, if a flash has been drawn since the map opened, the flash
    // at once at the new place, its grey as it was (before the first, the map alone: this turn's own flash comes
    // below if it's due) (the port's: UQM's world is stopped).
    private void FlashCurrentLocation()
    {
        if (LiveLook() != _drawnLook)
        {
            DrawMap();
            if (_flashed)
                _draws.Add(FlashDraw());
        }
        if (_clock < _flashNext)
            return;
        _flashNext = _clock + FlashPause;
        if (_flashLevel == 0 || _flashLevel == FlashTop)
            _flashStep = -_flashStep;
        _flashLevel = (byte)(_flashLevel + _flashStep);
        _draws.Add(FlashDraw());
        _flashed = true;
    }

    private StarMapDraw FlashDraw() =>
        Draw(StarMapDrawKind.Flash, UniverseToDisplayX(ShipPlace.X), UniverseToDisplayY(ShipPlace.Y)) with { Level = _flashLevel };

    // UpdateCursorInfo: the snap to the biggest star (or the portal) at the cursor's pixel, the readout.
    private void UpdateCursorInfo()
    {
        short ptX = UniverseToDisplayX(Cursor.X), ptY = UniverseToDisplayY(Cursor.Y);
        var stars = _stars.Of(QuasiSpace).Stars;
        int best = -1;
        for (int i = FindStar(stars, -1, Cursor, 75, 75); i >= 0; i = FindStar(stars, i, Cursor, 75, 75))
        {
            if (UniverseToDisplayX(stars[i].X) == ptX && UniverseToDisplayY(stars[i].Y) == ptY
                && (best < 0 || stars[i].Size >= stars[best].Size))
                best = i;
        }
        string buf = "";
        if (best >= 0)
        {
            Cursor = (stars[best].X, stars[best].Y);
            buf = _names.Cluster(stars[best]);
        }
        else
        {   // no star: the cursor's universe point is its pixel's
            Cursor = (Math.Clamp(DisplayToUniverseX(ptX), (short)0, (short)Units.MaxXUniverse),
                Math.Clamp(DisplayToUniverseY(ptY), (short)0, (short)Units.MaxYUniverse));
        }
        if (PortalOpen)
        {
            var portal = QuasiSpace ? (StarMap.QuasiPortalX, StarMap.QuasiPortalY) : (StarMap.ArilouPortalX, StarMap.ArilouPortalY);
            if (UniverseToDisplayX(portal.Item1) == ptX && UniverseToDisplayY(portal.Item2) == ptY)
            {
                Cursor = portal;
                buf = _names.GameString(PortalNameString);
            }
        }
        Title = Coordinates(Cursor);
        if (buf != _lastBuf)
        {
            _lastBuf = buf;
            DrawMessage(buf, -1, -1, SisMessageFlags.None);
        }
    }

    /// <summary>
    /// FindStar (starmap.c), as UQM walks it: from the star after
    /// <paramref name="last"/> (-1: the first), the next star within the
    /// bounds of the point, by the stars' order (sorted by y), or -1.
    /// </summary>
    internal static int FindStar(IReadOnlyList<Star> stars, int last, (short X, short Y) point, int xBounds, int yBounds)
    {
        // The array's end: a star at MAX_X_UNIVERSE << 1, MAX_Y_UNIVERSE << 1.
        int Y(int i) => i < stars.Count ? stars[i].Y : Units.MaxYUniverse << 1;
        int X(int i) => i < stars.Count ? stars[i].X : Units.MaxXUniverse << 1;
        int lo, hi = stars.Count - 1;
        if (last < 0)
            lo = 0;
        else if ((lo = last + 1) > hi)
            return -1;
        else
            hi = lo;
        int minY, maxY;
        if (yBounds <= 0)
            minY = maxY = point.Y;
        else
        {
            minY = point.Y - yBounds;
            maxY = point.Y + yBounds;
        }
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (Y(mid) >= minY)
                hi = mid - 1;
            else
                lo = mid + 1;
        }
        int at = lo;
        if (yBounds < 0 || Y(at) <= maxY)
        {
            int minX, maxX;
            if (xBounds <= 0)
                minX = maxX = point.X;
            else
            {
                minX = point.X - xBounds;
                maxX = point.X + xBounds;
            }
            do
            {
                if ((yBounds < 0 || Y(at) >= minY) && (xBounds < 0 || (X(at) >= minX && X(at) <= maxX)))
                    return at;
            } while (Y(++at) <= maxY);
        }
        return -1;
    }

    // UpdateFuelRequirement: the trip's straight distance and 5 hundredths more; none to the ship's own place or in QuasiSpace.
    private void UpdateFuelRequirement()
    {
        int dx = (short)(ShipPlace.X - Cursor.X), dy = (short)(ShipPlace.Y - Cursor.Y);
        uint f = (uint)((long)dx * dx + (long)dy * dy);
        int fuel = f == 0 || QuasiSpace ? 0 : (ushort)(UqmMath.SquareRoot(f) + FuelTankScale / 20);
        Status = $"{_names.GameString(FuelString)} {fuel / FuelTankScale}.{fuel % FuelTankScale / 10}";
    }

    /// <summary>
    /// DrawHyperCoords' words for a universe point: "XXX.X : YYY.Y", as
    /// sis.c's "%03u.%01u : %03u.%01u" of x / 10, x % 10, y / 10 and y % 10
    /// (C's division, printed unsigned: a negative part prints as 2^32 less
    /// it; stage 6b item 6, tests/golden/sis-boxes.json).
    /// </summary>
    public static string Coordinates((short X, short Y) p) => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"{(uint)(p.X / 10):D3}.{(uint)(p.X % 10):D1} : {(uint)(p.Y / 10):D3}.{(uint)(p.Y % 10):D1}");

    // Tab outside the search (the port's, co-op rule 11): the cursor to the next of the others on the map after the
    // one chosen (the first if none is, or it's gone), its label in the message box and its place in the title box.
    private void ChooseNext()
    {
        int next = 0;
        if (Chosen is { } chosen)
        {
            for (int i = 0; i < Targets.Count; ++i)
            {
                if (Targets[i].Key == chosen.Key)
                {
                    next = (i + 1) % Targets.Count;
                    break;
                }
            }
        }
        ShowChosen(Targets[next]);
    }

    // The cursor on a target where it is now, and its readout: the place in the title box, the label in the message box
    // (as UpdateCursorInfo's normal state), the fuel needed.
    private void ShowChosen(StarMapTarget t)
    {
        Chosen = t;
        var place = (Math.Clamp(t.X, (short)0, (short)Units.MaxXUniverse), Math.Clamp(t.Y, (short)0, (short)Units.MaxYUniverse));
        if (place != Cursor)
            UpdateCursorLocation(0, 0, place);
        Title = Coordinates(Cursor);
        if (t.Label != _lastBuf)
        {
            _lastBuf = t.Label;
            DrawMessage(t.Label, -1, -1, SisMessageFlags.None);
        }
        UpdateFuelRequirement();
    }

    // At each turn the cursor follows the target chosen as it moves (its readout with it), or, the target gone from
    // the map (out of the game, into another space), lets it go: the readout as the cursor's pixel gives it.
    private void FollowChosen()
    {
        if (Chosen is not { } chosen)
            return;
        StarMapTarget? now = null;
        foreach (var t in Targets)
        {
            if (t.Key == chosen.Key)
            {
                now = t;
                break;
            }
        }
        if (now is null)
        {
            Chosen = null;
            UpdateCursorInfo();
            UpdateFuelRequirement();
        }
        else if (now != chosen)
            ShowChosen(now);
    }

    // DrawSISMessageEx: false (nothing drawn) for a text in the editing state that's too wide for the box.
    private bool DrawMessage(string text, int cursorPos, int exPos, SisMessageFlags flags)
    {
        if ((flags & SisMessageFlags.ClearFlash) != 0)
            MessageFlashing = false;   // before the width check, as DrawSISMessageEx's
        if ((cursorPos >= 0 || exPos >= 0) && _messageFits is { } fits && !fits(text))
            return false;
        Message = new SisMessage(text, cursorPos, exPos, flags);
        if ((flags & SisMessageFlags.SetFlash) != 0)
            MessageFlashing = true;
        return true;
    }

    // ---------------------------------------------------------------- the search

    private sealed class Search
    {
        public Search(TextEntry entry, (short X, short Y) oldCursor)
        {
            Entry = entry;
            OldCursor = oldCursor;
        }

        public TextEntry Entry { get; }
        public (short X, short Y) OldCursor { get; }
        public bool Success { get; set; }
        public string LastText = "";
        public int FirstIndex = -1, CurIndex = -1, LastIndex = -1;
        public bool SingleClust, SingleMatch;
        public Rune[] Prefix = Array.Empty<Rune>(), Cluster = Array.Empty<Rune>();
        public bool HasPrefix, HasCluster;
        public int ClusterPos;
    }

    // DoStarSearch up to its text entry's input loop.
    private void StartSearch()
    {
        var oldCursor = Cursor;
        DrawMessage("", 0, 0, SisMessageFlags.SetFlash);
        var entry = new TextEntry("", SearchSize, _joystick);
        var search = new Search(entry, oldCursor);
        entry.Changed = e => OnStarNameChange(search, e);
        _sorted ??= SortStarsOnName();
        Input.SetMenuSounds(Arrows, MenuKeys.Select);
        Input.SetDefaultRepeat(_clock);
        Input.EnterCharacterMode();   // DoTextEntry's start
        Input.Flush();                // its DoInput's
        _search = search;
    }

    // A frame of DoTextEntry, then OnStarNameFrame: false when the entry is over.
    private bool SearchTurn(Search search)
    {
        if (_abort)
            return false;
        var typed = new StringBuilder();
        while (Input.NextCharacter() is char c)
            typed.Append(c);
        var keys = TextKeys.None;
        var pulsed = Input.Pulsed;
        foreach (var (menu, text) in TextKeyMap)
        {
            if ((pulsed & menu) != 0)
                keys |= text;
        }
        var step = search.Entry.Step(typed.ToString(), keys);
        for (int i = 0; i < search.Entry.Refusals; ++i)
            _sounds.Add(MenuSound.Failure);   // one for each refusal, as DoTextEntry plays them
        if ((step & TextEntryStep.Done) != 0)
        {
            search.Success = true;
            return false;
        }
        if ((step & TextEntryStep.Cancelled) != 0)
        {
            search.Success = false;
            return false;
        }
        if (Input.IsPulsed(MenuKeys.Next))
        {   // the next match
            MatchNextStar(search, false);
            if (search.CurIndex < 0)
            {
                _sounds.Add(MenuSound.Failure);
                return true;   // without the frame's pause
            }
            var star = _stars.Stars[_sorted![search.CurIndex]];
            UpdateCursorLocation(0, 0, (star.X, star.Y));
            DrawMatchedStarName(search);
            UpdateFuelRequirement();
        }
        FlashCurrentLocation();
        _clock += SearchFramePause;
        return true;
    }

    private static readonly (MenuKeys Menu, TextKeys Text)[] TextKeyMap =
    {
        (MenuKeys.Up, TextKeys.Up), (MenuKeys.Down, TextKeys.Down), (MenuKeys.Left, TextKeys.Left),
        (MenuKeys.Right, TextKeys.Right), (MenuKeys.PageUp, TextKeys.PageUp), (MenuKeys.PageDown, TextKeys.PageDown),
        (MenuKeys.Home, TextKeys.Home), (MenuKeys.End, TextKeys.End), (MenuKeys.Delete, TextKeys.Delete),
        (MenuKeys.Backspace, TextKeys.Backspace), (MenuKeys.Select, TextKeys.Select), (MenuKeys.EditCancel, TextKeys.Cancel),
    };

    private bool OnStarNameChange(Search search, TextEntry entry)
    {
        if (entry.Text != search.LastText)
        {   // the text changed: the search starts over
            search.LastText = entry.Text;
            MatchNextStar(search, true);
        }
        if (search.CurIndex < 0)
        {   // nothing found
            var flags = entry.Text.Length == 0 ? SisMessageFlags.SetFlash : SisMessageFlags.ClearFlash;
            if (entry.JoystickMode)
                flags |= SisMessageFlags.BlockCursor;
            return DrawMessage(entry.Text, entry.Cursor, -1, flags);
        }
        var star = _stars.Stars[_sorted![search.CurIndex]];
        UpdateCursorLocation(0, 0, (star.X, star.Y));
        DrawMatchedStarName(search);
        UpdateFuelRequirement();
        return true;
    }

    private void DrawMatchedStarName(Search search)
    {
        var star = _stars.Stars[_sorted![search.CurIndex]];
        var entry = search.Entry;
        if (search.SingleClust || search.SingleMatch)
            DrawMessage(_names.Cluster(star), -1, -1, SisMessageFlags.SetFlash);   // the whole name
        else
        {   // the text typed, the match's cluster in place of its last word
            var text = entry.Text.EnumerateRunes().Take(search.ClusterPos);
            string buf = string.Concat(text.Select(r => r.ToString())) + _names.GameString(star.NamePostfix);
            var flags = SisMessageFlags.ClearFlash | (entry.JoystickMode ? SisMessageFlags.BlockCursor : 0);
            DrawMessage(buf, entry.Cursor, search.ClusterPos + search.Cluster.Length, flags);
        }
        Title = Coordinates(Cursor);
    }

    // SortStarsOnName: by the cluster's name (strcmp: its bytes), then the prefix's number.
    private int[] SortStarsOnName()
    {
        var stars = _stars.Stars;
        var postfix = new Dictionary<int, byte[]>();
        byte[] Name(int i) => postfix.TryGetValue(stars[i].NamePostfix, out var b) ? b
            : postfix[stars[i].NamePostfix] = Encoding.UTF8.GetBytes(_names.GameString(stars[i].NamePostfix));
        int Compare(int a, int b)
        {
            if (stars[a].NamePostfix != stars[b].NamePostfix)
                return Name(a).AsSpan().SequenceCompareTo(Name(b));
            return stars[a].NamePrefix.CompareTo(stars[b].NamePrefix);
        }
        return Enumerable.Range(0, stars.Count).OrderBy(i => i, Comparer<int>.Create(Compare)).ToArray();
    }

    private static void SplitStarName(Search search, string buffer)
    {
        var r = buffer.EnumerateRunes().ToArray();
        int n = r.Length;
        var space = new Rune(' ');
        search.HasPrefix = search.HasCluster = false;
        search.Prefix = search.Cluster = Array.Empty<Rune>();
        search.ClusterPos = 0;
        int buf = 0, next = 0;
        while (next < n)
        {   // skip the leading spaces
            if (r[next++] != space)
                break;
            buf = next;
        }
        if (buf >= n)
            return;   // no text
        int prefix = buf;
        buf = next;
        while (next < n)
        {   // the first word
            if (r[next++] == space)
                break;
            buf = next;
        }
        int sep = -1;
        if (buf < n)
        {   // a space after it: skip the spaces
            sep = buf;
            buf = next;
            while (next < n)
            {
                if (r[next++] != space)
                    break;
                buf = next;
            }
        }
        search.HasCluster = true;
        if (buf >= n)
        {   // one word (and whatever spaces after it): the cluster only
            search.Cluster = r[prefix..];
            search.ClusterPos = prefix;
            return;
        }
        // the rest is the cluster's name, the first word its prefix
        search.Cluster = r[buf..];
        search.ClusterPos = buf;
        search.HasPrefix = true;
        search.Prefix = r[prefix..sep];
    }

    private int SkipStarCluster(int i)
    {
        var stars = _stars.Stars;
        int postfix = stars[_sorted![i]].NamePostfix;
        for (++i; i < stars.Count && stars[_sorted[i]].NamePostfix == postfix; ++i)
        {
        }
        return i;
    }

    // UniChar_toUpper in the C locale: only a to z.
    private static int Upper(Rune c) => c.Value is >= 'a' and <= 'z' ? c.Value - ('a' - 'A') : c.Value;

    private static bool StartsWith(Rune[] name, Rune[] start)
    {
        if (start.Length > name.Length)
            return false;
        for (int c = 0; c < start.Length; ++c)
        {
            if (Upper(start[c]) != Upper(name[c]))
                return false;
        }
        return true;
    }

    private int FindNextStarIndex(Search search, int from, bool withinCluster)
    {
        if (!search.HasCluster)
            return -1;   // nothing to search for
        var stars = _stars.Stars;
        int i;
        for (i = from; i < stars.Count; ++i)
        {
            var star = stars[_sorted![i]];
            var cluster = _names.GameString(star.NamePostfix).EnumerateRunes().ToArray();
            if (!StartsWith(cluster, search.Cluster))
            {   // no match: skip the rest of the cluster
                i = SkipStarCluster(i) - 1;
                continue;
            }
            if (search.HasPrefix && star.NamePrefix == 0)
                continue;   // a prefix given, and this star has none
            if (withinCluster)
                break;   // searching within the cluster: any star matches
            if (!search.HasPrefix)
            {   // the cluster's name only: its first star
                if (i == 0 || star.NamePostfix != stars[_sorted[i - 1]].NamePostfix)
                    break;
                i = SkipStarCluster(i) - 1;
                continue;
            }
            if (StartsWith(_names.Cluster(star).EnumerateRunes().ToArray(), search.Prefix))
                break;   // the prefix matches the star's whole name's start
        }
        return i < stars.Count ? i : -1;
    }

    private void MatchNextStar(Search search, bool reset)
    {
        if (reset)
            search.FirstIndex = -1;
        if (search.FirstIndex < 0)
        {   // the first search since the text changed
            search.CurIndex = -1;
            search.LastIndex = -1;
            search.SingleClust = false;
            search.SingleMatch = false;
            SplitStarName(search, search.Entry.Text);
        }
        search.CurIndex = FindNextStarIndex(search, search.CurIndex + 1, search.SingleClust);
        if (search.FirstIndex < 0)
            search.FirstIndex = search.CurIndex;
        if (search.CurIndex >= 0)
            search.LastIndex = search.CurIndex;
        else
        {   // wrapped round to the first match
            search.CurIndex = search.FirstIndex;
            if (search.FirstIndex == search.LastIndex && search.FirstIndex != -1)
            {
                if (!search.HasPrefix)
                    search.SingleClust = true;   // only one cluster matches
                else
                    search.SingleMatch = true;   // one star matches
            }
        }
    }
}
