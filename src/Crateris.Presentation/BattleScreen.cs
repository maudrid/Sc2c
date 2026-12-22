// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/process.c: PreProcessQueue's
// camera for two ships, CalcView, RedrawQueue's drawing; src/uqm/status.c's
// slots), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
// 1992-2002, and the UQM contributors, under the GNU GPL 2 or later.

using Crateris.Core.Combat;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Presentation;

/// <summary>
/// One player's camera on a battle (stage 4a item 12, decision 5): UQM's
/// camera between the player's ship and the enemy, zooming to keep both in
/// view. The battle's own camera (the host's moving frame) follows side 0's
/// first ship still fighting; its player takes it as it is
/// (<see cref="BattleFighterSnapshot.Followed"/>), so their view is UQM's
/// exactly. Every other player's view keeps its own offset from the
/// battle's frame, moved each frame as <c>PreProcessQueue</c> and
/// <c>CalcView</c> move UQM's for two ships: the elements as sent, plus the
/// offset, are where this camera's frame has them. In the last battle
/// (<see cref="BattleSnapshot.LastBattle"/>) it never zooms fully in, as
/// the battle's camera doesn't (endgame item 4).
/// </summary>
public sealed class BattleView
{
    private int? _battle;
    private bool _own;
    private BattleCamera _cam;
    // This camera's own scrolls added up since it took over (OffsetX wraps at the arena; this doesn't).
    private int _scrolledX, _scrolledY;

    /// <summary>The camera the frame is drawn from: its zoom and corner, and the scroll the stars move by.</summary>
    public BattleCamera Camera => _cam;

    /// <summary>What this camera's frame adds to the battle's places (world units, within the arena's size).</summary>
    public int OffsetX { get; private set; }

    /// <inheritdoc cref="OffsetX"/>
    public int OffsetY { get; private set; }

    /// <summary>Whether the camera is the player's own rather than the battle's.</summary>
    public bool Own => _own;

    /// <summary>How many of its last frames' views a camera keeps (<see cref="ViewOf"/>): more than a sound is repeated for.</summary>
    public const int KeptViews = 4 * BattleSoundFrame.RepeatFrames;

    // The views of the last frames drawn, by the battle's frame number (stage 6c item 4), oldest first.
    private readonly List<(int Frame, int OffsetX, int OffsetY, BattleCamera Camera)> _views = new();

    /// <summary>
    /// This camera's view of a battle frame it drew (<see cref="BattleCamera.Frame"/>):
    /// its offset and camera then; for a frame it never drew (its snapshot
    /// lost), the nearest earlier one it kept, else the earliest it kept
    /// (none before <see cref="Follow"/>: null).
    /// </summary>
    public (int OffsetX, int OffsetY, BattleCamera Camera)? ViewOf(int frame)
    {
        if (_views.Count == 0)
            return null;
        for (int i = _views.Count - 1; i >= 0; --i)
            if (_views[i].Frame <= frame)
                return (_views[i].OffsetX, _views[i].OffsetY, _views[i].Camera);
        return (_views[0].OffsetX, _views[0].OffsetY, _views[0].Camera);
    }

    /// <summary>
    /// Where a battle's sound is for this player (stage 6c item 4, for
    /// positional effects: stage 6c item 6): CalcSoundPosition's place,
    /// display pixels from the space window's centre at this camera's zoom,
    /// by this camera's view of the frame the place is in: a sound played
    /// at once (<paramref name="atOnce"/>) was placed in the coordinates of
    /// the frame before its own (<paramref name="frame"/> - 1), a flushed one
    /// in its own frame's (<see cref="ViewOf"/>: the nearest earlier view
    /// kept for one never drawn); null for a sound from the centre, or before
    /// any frame was drawn.
    /// </summary>
    public (int X, int Y)? SoundPlace(BattleSoundSnapshot sound, int frame, bool atOnce, int width, int height)
    {
        if (!sound.Placed || ViewOf(atOnce ? frame - 1 : frame) is not { } view)
            return null;
        var c = view.Camera;
        int x = Wrap(sound.X + view.OffsetX, width), y = Wrap(sound.Y + view.OffsetY, height);
        return (c.Display(x, c.OrgX) - (Core.Uqm.Units.SpaceWidth >> 1), c.Display(y, c.OrgY) - (Core.Uqm.Units.SpaceHeight >> 1));
    }

    /// <summary>
    /// Where a sound the player heard is for them (stage 6c item 6: a
    /// positional effect, <see cref="SoundPlace(BattleSoundSnapshot, int, bool, int, int)"/>
    /// by the cue's frame, a sound played at once by the view of the frame
    /// before), in a battle of that size.
    /// </summary>
    public (int X, int Y)? SoundPlace(Core.Session.SoundCue cue, int width, int height) =>
        SoundPlace(cue.Sound, (int)cue.Frame, cue.AtOnce, width, height);

    /// <summary>
    /// Where an element of the battle is for this player now (stage 6c
    /// item 6: a positional effect following its element, UQM's
    /// UpdateSoundPositions): its display primitive's point (a line's
    /// start, as the snapshot sends it) in display pixels from the space
    /// window's centre, by this camera's last frame drawn; null before any.
    /// </summary>
    public (int X, int Y)? ElementPlace(BattleElementSnapshot e, int width, int height)
    {
        if (_views.Count == 0)
            return null;
        var c = _cam;
        int x = Wrap(e.X + OffsetX, width), y = Wrap(e.Y + OffsetY, height);
        return (c.Display(x, c.OrgX) - (Core.Uqm.Units.SpaceWidth >> 1), c.Display(y, c.OrgY) - (Core.Uqm.Units.SpaceHeight >> 1));
    }

    // The frame's view kept (after Follow), a battle's own afresh.
    private void KeepView(int frame, bool fresh)
    {
        if (fresh)
            _views.Clear();
        _views.RemoveAll(v => v.Frame >= frame);   // a frame seen again (the battle held) is its latest view
        _views.Add((frame, OffsetX, OffsetY, _cam));
        if (_views.Count > KeptViews)
            _views.RemoveAt(0);
    }

    /// <summary>The frame's camera for <paramref name="viewer"/> in <paramref name="b"/>, after its last.</summary>
    public void Follow(BattleSnapshot b, string viewer)
    {
        bool fresh = _battle != b.Id;
        FollowCamera(b, viewer, fresh);
        KeepView(b.Camera.Frame, fresh);
    }

    private void FollowCamera(BattleSnapshot b, string viewer, bool fresh)
    {
        _battle = b.Id;
        var me = b.FighterOf(viewer);
        var host = b.Camera;
        if (me is null || me.Followed)
        {
            // The battle's camera: from its own, the frame as the host's (a jump: the stars placed afresh).
            _cam = _own && !fresh ? host with { ViewState = 2 } : host;
            _own = false;
            OffsetX = OffsetY = 0;
            return;
        }
        if (fresh || !_own)
        {   // From the battle's camera as it is: the same zoom and frame (the stars placed afresh: BattleScreen).
            _cam = host with { ViewState = 2 };
            _own = true;
            OffsetX = OffsetY = 0;
            _scrolledX = _scrolledY = 0;
            if (fresh)
                return;
        }
        var zoom = host.Step ? BattleZoom.Step : BattleZoom.Smooth;
        int w = b.Width, h = b.Height;
        int minimum = host.Step ? 0 : 1 << BattleCamera.ZoomShift;
        int zoomOut = _cam.ZoomOut;

        // PreProcessQueue with two ships, the player's and the enemy's (a gone one not followed).
        var ships = new List<(int X, int Y)>();
        if (!me.Status.Gone)
            ships.Add((Wrap(me.X + OffsetX, w), Wrap(me.Y + OffsetY, h)));
        if (!b.Enemy.Gone)
            ships.Add((Wrap(b.EnemyX + OffsetX, w), Wrap(b.EnemyY + OffsetY, h)));
        int originX = w >> 1, originY = h >> 1;
        int reduction = zoomOut;
        for (int i = 0; i < ships.Count; ++i)
        {
            if (i == 0)
                (originX, originY) = (Battle.DisplayAlign(ships[0].X), Battle.DisplayAlign(ships[0].Y));
            int dx = Battle.WrapDelta(Battle.DisplayAlign(ships[i].X) - originX, w);
            int dy = Battle.WrapDelta(Battle.DisplayAlign(ships[i].Y) - originY, h);
            originX = Battle.DisplayAlign(originX + (dx >> 1));
            originY = Battle.DisplayAlign(originY + (dy >> 1));
            reduction = Battle.CalcReduction(zoom, zoomOut, (short)Math.Abs(dx), (short)Math.Abs(dy), b.LastBattle);
        }
        if (ships.Count == 0 && reduction < minimum)
            reduction = minimum;

        // CalcView: the scroll that centres the camera, and the zoom.
        int sx = Battle.WrapDelta((w >> 1) - originX, w), sy = Battle.WrapDelta((h >> 1) - originY, h);
        if (ships.Count == 1)
        {
            sx = Math.Clamp(sx, -Core.Uqm.Units.OrgJumpX, Core.Uqm.Units.OrgJumpX);
            sy = Math.Clamp(sy, -Core.Uqm.Units.OrgJumpY, Core.Uqm.Units.OrgJumpY);
        }
        if (ships.Count == 0)
            sx = sy = 0;
        int view;
        short orgX = (short)_cam.OrgX, orgY = (short)_cam.OrgY;
        if (zoomOut == reduction)
            view = sx == 0 && sy == 0 && host.ScrollX == 0 && host.ScrollY == 0 ? 0 : 1;
        else
        {
            reduction = Battle.ZoomTo(zoom, zoomOut, reduction, ships.Count);
            (orgX, orgY) = Battle.SpaceOrg(zoom, new ArenaSize(w, h), reduction);
            zoomOut = reduction;
            view = 2;
        }
        OffsetX = Wrap(OffsetX + sx, w);
        OffsetY = Wrap(OffsetY + sy, h);
        // Unwrapped: the farther star planes are wider than the arena (BattleGalaxy.Place).
        _scrolledX += sx;
        _scrolledY += sy;
        // The stars move with the battle's frame and this camera's on it.
        _cam = new BattleCamera(view, (short)(host.ScrollX + sx), (short)(host.ScrollY + sy), zoomOut, orgX, orgY, host.Step,
            host.Frame, host.ScrolledX + _scrolledX, host.ScrolledY + _scrolledY);
    }

    private static int Wrap(int v, int size) => ((v % size) + size) % size;

    /// <summary>An element of the battle in this camera's frame (a line's end kept its distance from its start, as UQM's).</summary>
    public BattleElementSnapshot InFrame(BattleElementSnapshot e, int width, int height)
    {
        if (OffsetX == 0 && OffsetY == 0)
            return e;
        short x = (short)Wrap(e.X + OffsetX, width), y = (short)Wrap(e.Y + OffsetY, height);
        return e with { X = x, Y = y, X2 = (short)(x + (e.X2 - e.X)), Y2 = (short)(y + (e.Y2 - e.Y)) };
    }
}

/// <summary>
/// What the pick screen shows that the battle's snapshot doesn't (stage 4b
/// item 10): the choosing player's flagship's name, and as the cursor's
/// ship its commander, crew and crew pods' room (GLOBAL_SIS's), and a fleet
/// ship's race's icons and its captain's name (its race strings').
/// </summary>
public interface IPickLook
{
    /// <summary>The player's flagship's name (GLOBAL_SIS (ShipName)).</summary>
    string ShipName(string player);

    /// <summary>The player's flagship as the cursor lights it: its commander, crew enlisted and crew pods' room.</summary>
    PickShipLit Flagship(string player);

    /// <summary>A ship's (data/ships.json's id) status icons' sheet, or null.</summary>
    string? Icons(string ship);

    /// <summary>A captain's name: <paramref name="captain"/> of the ship's race's strings.</summary>
    string Captain(string ship, int captain);
}

/// <summary>
/// A battle drawn for one player as UQM draws it (stage 4a item 12): the
/// space window each frame (the stars' three planes, then every element at
/// the zoom's size, from <see cref="BattleView"/>'s camera), the status
/// panel's two slots (the enemy's above, the player's own below, drawn
/// incrementally as UQM's: <see cref="Status"/>'s calls are only what
/// changed; in the last battle the Sa-Matra's slot is its captain's window
/// alone, endgame item 4), and the arena's minimap over the space window's
/// corner (this port's: UQM's arena is never bigger than its widest view).
/// </summary>
public sealed class BattleScreen
{
    /// <summary>The space window: the screen's left, beside the status panel.</summary>
    public static readonly URect SpaceClip = new(0, 0, UqmCanvas.SpaceWidth, UqmCanvas.SpaceHeight);

    public const int MinimapWidth = 48, MinimapMargin = 4;

    private readonly UqmCanvas _canvas;
    private readonly BattleStatus _status;
    private readonly Func<BattleShipStatus, string?, StatusShip> _statusShip;
    private readonly BattleView _view = new();
    private BattleGalaxy? _galaxy;
    private int? _battle;
    private int _frame;
    private bool _wasOwn;
    private bool _enemyShown, _mineShown;
    // The enemy ship whose status is shown: its ship and captain (another is shown afresh; so is the same one seen with
    // crew after none, StatusFrame).
    // The ship, captain and arrival (BattleShipStatus.Arrival: a ship come in afresh, its snapshots through the
    // change lost, the same race and captain: audit finding F44) the slot was drawn for.
    private (string Ship, int Captain, int Arrival) _enemyShownAs;
    // The enemy's crew last seen (0 while gone): 0 to more is a ship back.
    private int _enemyCrewSeen;
    // The player's own ship as its slot shows it, and its crew last seen (0 while gone), as the enemy's: the host's
    // fleet ship or flagship picked after another (stage 4b item 10) is shown afresh.
    private (string Ship, int Captain, int Arrival) _mineShownAs;
    private int _mineCrewSeen;

    /// <param name="canvas">Where the status panel's calls go (<see cref="Status"/>), and the pick screen's.</param>
    /// <param name="statusShip">A ship's look in the panel from its status (and its player, null for the enemy): its icons, captain and names.</param>
    /// <param name="pick">The pick screen's looks (none: the pick screen isn't drawn).</param>
    /// <param name="minimap">Whether the arena's minimap is drawn (not in Super Melee, whose arena is UQM's and always in view: question 44).</param>
    public BattleScreen(UqmCanvas canvas, Func<BattleShipStatus, string?, StatusShip> statusShip, IPickLook? pick = null, bool minimap = true)
    {
        _minimap = minimap;
        _canvas = canvas;
        _status = new BattleStatus(canvas);
        _statusShip = statusShip;
        _pickLook = pick;
        _pick = new PickScreenDrawing(canvas);
    }

    private readonly bool _minimap;
    private readonly IPickLook? _pickLook;
    private readonly PickScreenDrawing _pick;
    private BattleArmadaSnapshot? _armadaDrawn;

    /// <summary>
    /// Where the pick screen's highlight flashes (DoPickBattleShip's, on
    /// the cursor), in the screen's pixels, while the player chooses; null
    /// otherwise.
    /// </summary>
    public URect? PickFlash { get; private set; }

    public BattleView View => _view;

    /// <summary>The status panel's calls made by the last frame (the canvas's; whoever paints them clears it).</summary>
    public List<UqmDraw> Status => _canvas.Drawn;

    /// <summary>Whether the last frame was a new battle's first: the status panel is drawn afresh, the screen should be cleared first.</summary>
    public bool Fresh { get; private set; }

    /// <summary>
    /// A frame of <paramref name="b"/> as <paramref name="viewer"/> sees it:
    /// the status panel's changes added to <see cref="Status"/>, and the
    /// space window's calls returned, the window cleared first, the minimap
    /// last; null for a frame already drawn (the host's pause sends the same
    /// one again: nothing new is drawn). After a frame missed (a snapshot
    /// lost, or two in one of the screen's frames), the first seen, or the
    /// camera passing between the battle's and the player's own, the stars
    /// are placed afresh (<see cref="BattleGalaxy.Place"/>), else moved as
    /// UQM moves them. The stars are drawn from UQM's own space round the
    /// view (InitGalaxy's stars cover it only), whatever the arena's size.
    /// </summary>
    /// <param name="sizeOf">A big sheet's id at a zoom's size (<see cref="BattleSpace.SizeOf"/>).</param>
    public List<UqmDraw>? Frame(BattleSnapshot b, string viewer, Func<string, int, string> sizeOf)
    {
        Fresh = _battle != b.Id;
        if (!Fresh && b.Camera.Frame == _frame)
        {
            // The battle held (the host's pause, or the host choosing alone): the pick screen as its cursor moves.
            var armada = b.FighterOf(viewer)?.Armada;
            if (Equals(armada, _armadaDrawn))
                return null;
            if (armada?.Pick is not null || _armadaDrawn?.Pick is null)
            {
                PickScreen(b, viewer);
                return new List<UqmDraw>();
            }
            // The pick closed before the battle's next frame (audit finding F45): the space window drawn again over
            // it as it stands, its camera and stars where they were (the player's own camera not moved again).
            var again = SpaceWindow(b, viewer, _view.Camera, sizeOf);
            PickScreen(b, viewer);
            return again;
        }
        if (Fresh)
        {
            _battle = b.Id;
            _galaxy = new BattleGalaxy(Battle.Galaxy(b.StarSeed));
            _enemyShown = _mineShown = false;
        }
        _view.Follow(b, viewer);
        var cam = _view.Camera;
        var zoom = cam.Step ? BattleZoom.Step : BattleZoom.Smooth;
        var (sx, sy) = Battle.SpaceOrg(zoom, ArenaSize.Uqm, cam.ZoomOut);
        var stars = cam with { OrgX = sx, OrgY = sy };
        if (Fresh || cam.Frame != _frame + 1 || _view.Own != _wasOwn)
            _galaxy!.Place(stars);
        else
            _galaxy!.Move(stars);
        _frame = cam.Frame;
        _wasOwn = _view.Own;
        StatusFrame(b, viewer);
        var drawn = SpaceWindow(b, viewer, cam, sizeOf);
        PickScreen(b, viewer);
        return drawn;
    }

    // The space window's calls: its clear, the stars as placed, the elements in the camera's frame, the minimap.
    private List<UqmDraw> SpaceWindow(BattleSnapshot b, string viewer, BattleCamera cam, Func<string, int, string> sizeOf)
    {
        var prims = _galaxy!.Prims
            .Concat(b.Elements.Select(e => BattleSpace.Of(_view.InFrame(e, b.Width, b.Height), cam, sizeOf)));
        var drawn = new List<UqmDraw> { new(UqmDrawKind.Clear, 0, 0, SpaceClip.W, SpaceClip.H, default, Clip: SpaceClip) };
        drawn.AddRange(prims.Select(p => Draw(p, cam.Scale)));
        if (_minimap)
            Minimap(b, viewer, drawn);
        return drawn;
    }

    /// <summary>
    /// The pick screen over the space window while <paramref name="viewer"/>
    /// chooses their next ship (stage 4b item 10; GetArmadaStarShip): the
    /// pick frame with their fleet ships (DrawArmadaPickShip), the cursor's
    /// ship's captain and crew (DoPickBattleShip), drawn after the space
    /// window's calls (into <see cref="Status"/>'s), every frame the battle
    /// moves (it runs on while another player fights: decision 2), or as
    /// the cursor moves while it's held. Only the player choosing sees it.
    /// </summary>
    private void PickScreen(BattleSnapshot b, string viewer)
    {
        var armada = b.FighterOf(viewer)?.Armada;
        _armadaDrawn = armada;
        if (armada?.Pick is not { } cursor || _pickLook is null)
        {
            PickFlash = null;
            return;
        }
        _pick.Draw(_pickLook.ShipName(viewer),
            armada.Ships.Select(s => new PickShip(s.Slot, _pickLook.Icons(s.Ship), s.Exit is not null, s.Crew)));
        PickShipLit? lit = cursor.OnFlagship ? _pickLook.Flagship(viewer)
            : armada.InSlot(cursor.Slot!.Value) is { CanPick: true } ship
                ? new PickShipLit(_pickLook.Captain(ship.Ship, ship.Captain), ship.Crew, ship.MaxCrew)
                : null;
        _pick.Select(cursor.Row, cursor.Column, lit);
        PickFlash = _pick.Flash;
    }

    private static StatusState State(BattleShipStatus s) => new(s.Crew, s.Energy, s.Flags, s.ElementCrew, s.LifeSpan, s.Gone,
        s.CaptainSpecial, s.Marks);

    // The two slots, the enemy's first. In the last battle the player's comes first (endgame item 4): the Sa-Matra's
    // captain's window reaches the player's slot's top row, and UQM stamps it after the player's panel is drawn there
    // (the flagship's ship_preprocess runs before the Sa-Matra's); a player's ship coming in later draws its panel
    // over that row, as UQM's next ship does.
    private void StatusFrame(BattleSnapshot b, string viewer)
    {
        if (!b.LastBattle)
            EnemyStatus(b);
        MineStatus(b, viewer);
        if (b.LastBattle)
            EnemyStatus(b);
    }

    private void EnemyStatus(BattleSnapshot b)
    {
        // spawn_ship's InitShipStatus (ship_preprocess's first frame): each enemy ship coming in has its status drawn
        // afresh, in the frame it's first seen: another ship or captain, or one with crew after frames seen without (an
        // infinite fleet's back with its element, its new captain maybe the old one's; a Pkunk reborn, new_pkunk's
        // APPEARING, whether its status stopped or frames missed through its death and rebirth left it running).
        bool fresh = !_enemyShown || _enemyShownAs != (b.Enemy.Ship, b.Enemy.Captain, b.Enemy.Arrival)
            || _enemyCrewSeen == 0 && b.Enemy.Crew > 0 && !b.Enemy.Gone;
        _enemyCrewSeen = b.Enemy.Gone ? 0 : b.Enemy.Crew;   // a ship gone is none there
        if (!fresh)
            _status.Update(BattleStatus.EnemySlot, State(b.Enemy));
        else
        {
            // The Sa-Matra in the last battle: its captain's window alone (ship_preprocess's IN_LAST_BATTLE branch).
            if (b.LastBattle)
                _status.InitCaptainOnly(BattleStatus.EnemySlot, _statusShip(b.Enemy, null), State(b.Enemy));
            else
                _status.Init(BattleStatus.EnemySlot, _statusShip(b.Enemy, null), State(b.Enemy));
            _enemyShown = true;
            _enemyShownAs = (b.Enemy.Ship, b.Enemy.Captain, b.Enemy.Arrival);
        }
    }

    private void MineStatus(BattleSnapshot b, string viewer)
    {
        if (b.FighterOf(viewer) is not { } me)
            return;
        // The player's slot likewise: a ship of theirs coming in after another (the host's next pick: another ship or
        // captain, or one with crew after frames of their last gone; while they choose, the snapshot keeps the last
        // ship's status, gone) is drawn afresh as it comes in.
        bool mineFresh = !_mineShown || _mineShownAs != (me.Status.Ship, me.Status.Captain, me.Status.Arrival)
            || _mineCrewSeen == 0 && me.Status.Crew > 0 && !me.Status.Gone;
        _mineCrewSeen = me.Status.Gone ? 0 : me.Status.Crew;
        if (!_mineShown && me.Status.Gone)
            return;   // no ship of theirs in it yet (the host choosing their first): the slot is drawn as one comes in
        if (mineFresh)
        {
            _status.Init(BattleStatus.PlayerSlot, _statusShip(me.Status, viewer), State(me.Status));
            _mineShown = true;
            _mineShownAs = (me.Status.Ship, me.Status.Captain, me.Status.Arrival);
        }
        else
            _status.Update(BattleStatus.PlayerSlot, State(me.Status));
    }

    /// <summary>
    /// Whether a ship's panel shows its captain (PLAYER_CAPTAIN: the crew as
    /// a number, the captain's own unit): its description's flag, or the
    /// flagship's, which init_sis sets outside Super Melee (sis_ship.c).
    /// </summary>
    public static bool PlayerCaptain(string ship, ShipFlags flags) =>
        (flags & ShipFlags.PlayerCaptain) != 0 || ship == ShipDescriptions.Flagship;

    /// <summary>A colour as an element keeps it (RGB15) on the screen (each 5 bits to 8, as UQM's).</summary>
    public static Rgb FromRgb15(int c)
    {
        static byte C(int v) => (byte)((v << 3) | (v >> 2));
        return new Rgb(C((c >> 10) & 31), C((c >> 5) & 31), C(c & 31));
    }

    // DrawBatch's call for a primitive: in the space window, at the zoom's graphic scale.
    private static UqmDraw Draw(BattlePrim p, int scale) => p.Type switch
    {
        PrimType.Stamp => new UqmDraw(UqmDrawKind.Stamp, p.X, p.Y, Sheet: p.Sheet, Frame: p.Frame, Clip: SpaceClip, Scale: scale),
        PrimType.StampFill => new UqmDraw(UqmDrawKind.FilledStamp, p.X, p.Y, Color: FromRgb15(p.Color), Sheet: p.Sheet, Frame: p.Frame,
            Clip: SpaceClip, Scale: scale),
        PrimType.Line => new UqmDraw(UqmDrawKind.Line, p.X, p.Y, p.X2, p.Y2, FromRgb15(p.Color), Clip: SpaceClip),
        _ => new UqmDraw(UqmDrawKind.Point, p.X, p.Y, Color: FromRgb15(p.Color), Clip: SpaceClip),
    };

    private static readonly Rgb MapFrame = new(0x52, 0x52, 0x52), MapBack = new(0, 0, 0), Mine = new(0x00, 0xFF, 0x00),
        Teammate = new(0x52, 0x52, 0xFF), Enemy = new(0xFF, 0x00, 0x00), Wreck = new(0x84, 0x84, 0x84);

    /// <summary>The minimap's box, in the space window's bottom right: the arena, in its proportions.</summary>
    public static URect MinimapRect(int width, int height)
    {
        int h = Math.Max(1, MinimapWidth * height / width);
        return new URect(SpaceClip.W - MinimapWidth - MinimapMargin - 2, SpaceClip.H - h - MinimapMargin - 2, MinimapWidth + 2, h + 2);
    }

    // The arena with every ship as a dot, centred on the player's own (on the enemy without one).
    private void Minimap(BattleSnapshot b, string viewer, List<UqmDraw> drawn)
    {
        var box = MinimapRect(b.Width, b.Height);
        drawn.Add(new UqmDraw(UqmDrawKind.Rect, box.X, box.Y, box.W, box.H, MapBack, Clip: SpaceClip));
        drawn.Add(new UqmDraw(UqmDrawKind.Outline, box.X, box.Y, box.W, box.H, MapFrame, Clip: SpaceClip));
        var me = b.FighterOf(viewer);
        int cx = me?.X ?? b.EnemyX, cy = me?.Y ?? b.EnemyY;
        int iw = box.W - 2, ih = box.H - 2;
        void Dot(int x, int y, Rgb c)
        {
            int mx = box.X + 1 + iw / 2 + BattleSnapshot.Wrap(x - cx, b.Width) * iw / b.Width;
            int my = box.Y + 1 + ih / 2 + BattleSnapshot.Wrap(y - cy, b.Height) * ih / b.Height;
            mx = Math.Clamp(mx, box.X + 1, box.X + box.W - 3);
            my = Math.Clamp(my, box.Y + 1, box.Y + box.H - 3);
            drawn.Add(new UqmDraw(UqmDrawKind.Rect, mx, my, 2, 2, c, Clip: SpaceClip));
        }
        foreach (var f in b.Fighters.Where(f => f.PlayerId != viewer))
            Dot(f.X, f.Y, f.Status.Gone || f.Status.Crew == 0 ? Wreck : Teammate);
        if (!b.Enemy.Gone)
            Dot(b.EnemyX, b.EnemyY, Enemy);
        if (me is not null)
            Dot(me.X, me.Y, me.Status.Gone || me.Status.Crew == 0 ? Wreck : Mine);
    }
}
