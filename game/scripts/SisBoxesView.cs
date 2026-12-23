// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/sis.c's SetFlashRect: the
// highlight's merge factors and speed), Copyright Paul Reiche, Fred Ford
// and Toys for Bob, Inc. 1992-2002, and the UQM contributors, under the
// GNU GPL 2 or later.

using System;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Session;
using Crateris.Core.World;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The SIS boxes in flight (stage 6b item 6): UQM's title box (the
/// coordinates, a planet's name) and message box (the place's name, the
/// AUTO-PILOT or OUT OF FUEL blink) above the system screen, and the status
/// area's message box (the date) at the top of the left panel, drawn by
/// <see cref="FlightBoxes"/> from this player's ship in the snapshot onto
/// UQM's screen (<see cref="ScreenRaster"/>, kept between frames) and shown
/// at the system screen's scale. In hyperspace, QuasiSpace, a system and
/// orbit; hidden on the other screens, where the boxes aren't drawn. The
/// star map's readout goes in the same boxes (<see cref="MapReadout"/>,
/// 6b item 7's view sets it while the map is open).
/// </summary>
public partial class SisBoxesView : Node2D
{
    private const long FlashTicks = 840 / 16;   // ONE_SECOND / 16: on, then off

    private readonly StarMap _map;
    private readonly Vector2 _screenAt, _statusAt;
    private UqmCanvas? _canvas;
    private ScreenRaster? _raster;
    private FlightBoxes? _boxes;
    private ImageTexture? _texture;
    private Names? _names;
    private bool _changed;

    /// <param name="map">The stars (a system's place and name).</param>
    /// <param name="systemScreenAt">Where the system screen's corner (UQM's SIS_ORG) is on the window.</param>
    /// <param name="statusAt">Where the status area's corner is on the window.</param>
    public SisBoxesView(StarMap map, Vector2 systemScreenAt, Vector2 statusAt)
    {
        _map = map;
        _screenAt = systemScreenAt;
        _statusAt = statusAt;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public SisBoxesView() : this(null!, default, default)
    {
    }

    /// <summary>Whether something covers the status area (the cargo display, the roster...): its message box isn't drawn.</summary>
    public bool StatusCovered { get; set; }

    /// <summary>
    /// Where the status area's message box (the date) is drawn: at the top
    /// of the left panel, level with the title and message boxes, the
    /// status text starting below it (<see cref="TextTop"/>), as long as
    /// that may be. UQM's is under the flagship's picture, which the port's
    /// text is in place of.
    /// </summary>
    private Rect2 StatusBox => new(_statusAt.X + (SisBoxes.StatusRect.X - UqmCanvas.SpaceWidth - UqmCanvas.SafeX) * SisScreen.Scale,
        _screenAt.Y + (SisBoxes.TitleRect.Y - UqmCanvas.SisOrgY) * SisScreen.Scale,
        SisBoxes.StatusRect.W * SisScreen.Scale, SisBoxes.StatusRect.H * SisScreen.Scale);

    /// <summary>Where the status text starts below the message box, or null with none shown.</summary>
    public float? TextTop => Visible && !StatusCovered ? StatusBox.End.Y + 4 : null;

    /// <summary>The star map's readout while this player's map is open (6b item 7), else null.</summary>
    public Func<StarMapReadout?>? MapReadout { get; set; }

    /// <summary>UQM's clock, in its ticks (ONE_SECOND 840).</summary>
    private static long Now => (long)(Time.GetTicksMsec() * 840 / 1000);

    /// <summary>The content: the Tiny font, the game's strings and the names.</summary>
    public void UseContent(ContentPackage content, Names names)
    {
        var tiny = UqmFont.Load(content, "font.tiny");
        var strings = GameStrings.Load(content);
        _names = names;
        _canvas = new UqmCanvas(_ => 1, (_, _) => default, new System.Collections.Generic.Dictionary<string, int> { ["tiny"] = tiny.Leading });
        _raster = new ScreenRaster((_, _) => throw new InvalidOperationException("the SIS boxes draw no frames"), _ => tiny);
        _boxes = new FlightBoxes(i => strings[i], tiny);
    }

    /// <summary>
    /// The player's boxes this frame, as their ship stands in the snapshot:
    /// whether they're shown (in flight or orbit, with the content).
    /// </summary>
    public bool Show(PlayerSession player)
    {
        if (_boxes is null || _canvas is null || _raster is null || _names is null)
            return false;
        var state = State(player);
        _boxes.Frame(_canvas, state, Now);
        if (_canvas.Drawn.Count > 0)
        {
            _raster.Paint(_canvas.Drawn);
            _canvas.Drawn.Clear();
            _changed = true;
        }
        QueueRedraw();
        return state.View != FlightView.None;
    }

    // The ship's state as the boxes show it.
    private FlightBoxState State(PlayerSession player)
    {
        var snap = player.Snapshot;
        if (snap is null || player.Me is not { } me)
            return new FlightBoxState(FlightView.None, default, "", "", false, false, false, 1, 1, 2155);
        var view = player.Screen switch
        {
            PlayerScreen.Hyperspace => me.InQuasiSpace ? FlightView.QuasiSpace : FlightView.Hyperspace,
            PlayerScreen.System => me.Activity == Activity.InnerSystem ? FlightView.InnerSystem : FlightView.OuterSystem,
            PlayerScreen.Orbit => FlightView.Orbit,
            _ => FlightView.None,
        };
        (short X, short Y) universe = ((short)me.UniverseX, (short)me.UniverseY);
        string cluster = "", planet = "";
        if (view is not (FlightView.Hyperspace or FlightView.QuasiSpace or FlightView.None))
        {
            if (me.SystemStar is not int number || number < 0 || number >= _map.Stars.Count)
                view = FlightView.None;
            else
            {
                var star = _map.Stars[number];
                universe = (star.X, star.Y);
                cluster = _names!.Cluster(star);
                if ((me.InnerPlanet ?? me.OrbitPlanet) is int p)
                    planet = _names.PlanetName(star, p);
            }
        }
        return new FlightBoxState(view, universe, cluster, planet, me.Autopilot is not null, me.Fuel == 0, me.Wrecked,
            snap.Month, snap.Day, snap.Year, view == FlightView.None ? null : MapReadout?.Invoke());
    }

    public override void _Process(double delta)
    {
        if (!_changed || _raster is null)
            return;
        using var image = Image.CreateFromData(ScreenRaster.Width, ScreenRaster.Height, false, Image.Format.Rgba8, _raster.Rgba);
        if (_texture is null)
            _texture = ImageTexture.CreateFromImage(image);
        else
            _texture.Update(image);
        _changed = false;
    }

    public override void _Draw()
    {
        if (_texture is null)
            return;
        // Above the system screen: the title and message boxes, where UQM's are about its SIS window.
        var sisOrigin = new Vector2(UqmCanvas.SisOrgX, UqmCanvas.SisOrgY);
        Box(SisBoxes.TitleRect, _screenAt, sisOrigin);
        Box(SisBoxes.MessageRect, _screenAt, sisOrigin);
        // The status area's message box, above the status text.
        if (!StatusCovered)
            Box(SisBoxes.StatusRect, StatusBox.Position, new Vector2(SisBoxes.StatusRect.X, SisBoxes.StatusRect.Y));
        // The message box's flash (the star map's search): half again as bright every other sixteenth of a second.
        if (_boxes?.Flash is { } f && Now / FlashTicks % 2 == 0)
        {
            var r = new Rect2(f.X, f.Y, f.W, f.H);
            DrawTextureRectRegion(_texture, new Rect2(_screenAt + (r.Position - sisOrigin) * SisScreen.Scale,
                r.Size * SisScreen.Scale), r, new Color(1.5f, 1.5f, 1.5f));
        }
    }

    // A box of UQM's screen drawn at the system screen's scale, its place from an origin of UQM's put at `at`.
    private void Box(URect box, Vector2 at, Vector2 origin)
    {
        var r = new Rect2(box.X, box.Y, box.W, box.H);
        DrawTextureRectRegion(_texture!, new Rect2(at + (r.Position - origin) * SisScreen.Scale, r.Size * SisScreen.Scale), r);
    }
}
