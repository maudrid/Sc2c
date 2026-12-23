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
/// area's message box (the date), drawn by
/// <see cref="FlightBoxes"/> from this player's ship in the snapshot onto
/// UQM's screen (<see cref="ScreenRaster"/>, kept between frames) and shown
/// at the system screen's scale. In hyperspace, QuasiSpace, a system and
/// orbit; on the space window's other screens (a landing, a talk, an
/// encounter) the title and message boxes stand as they were, but for the
/// starbase commander's talk, which has its own, and where the flight has
/// drawn none yet (a game loaded at a talk): the place's names. The
/// star map's readout goes in the same boxes (<see cref="MapReadout"/>,
/// 6b item 7's view sets it while the map is open).
/// </summary>
public partial class SisBoxesView : Node2D
{
    private const long FlashTicks = 840 / 16;   // ONE_SECOND / 16: on, then off

    private readonly StarMap _map;
    private UqmCanvas? _canvas;
    private ScreenRaster? _raster;
    private FlightBoxes? _boxes;
    private ImageTexture? _texture;
    private Names? _names;
    private bool _changed;
    private Func<(ScreenRaster, FlightBoxes)>? _new;

    // What the title and message boxes have in them.
    private enum Holds { Nothing, Flight, Commander, Place }
    private Holds _holds;

    /// <param name="map">The stars (a system's place and name).</param>
    public SisBoxesView(StarMap map)
    {
        _map = map;
        Position = SisScreen.ScreenAt;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public SisBoxesView() : this(null!)
    {
    }

    /// <summary>Whether something covers the status area (the cargo display, the roster...): its message box isn't drawn.</summary>
    public bool StatusCovered { get; set; }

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
        _new = () => (new ScreenRaster((_, _) => throw new InvalidOperationException("the SIS boxes draw no frames"), _ => tiny),
            new FlightBoxes(i => strings[i], tiny));
        Reset();
    }

    /// <summary>Another game: the boxes are drawn afresh.</summary>
    public void Reset()
    {
        if (_new is null)
            return;
        (_raster, _boxes) = _new();
        _texture = null;
        _changed = false;
        _holds = Holds.Nothing;
        QueueRedraw();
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
        _flying = state.View != FlightView.None;
        QueueRedraw();
        _boxes.Frame(_canvas, state, Now);
        if (_flying)
            _holds = Holds.Flight;
        else if (!FlightPanelView.On(player.Screen))
            return false;
        else if (player.Screen == PlayerScreen.Comm && player.Talk?.Script == "starbas")
        {
            if (_holds != Holds.Commander)
                _boxes.Commander(_canvas);
            _holds = Holds.Commander;
        }
        else if (_holds is Holds.Nothing or Holds.Commander && player.Me is { } me)
        {
            var (star, planet) = Place(me);
            _boxes.Place(_canvas, star is not null ? SisPlace.System : me.InQuasiSpace ? SisPlace.QuasiSpace : SisPlace.Hyperspace,
                star is { } s ? _names.Cluster(s) : "", planet);
            _holds = Holds.Place;
        }
        if (_canvas.Drawn.Count > 0)
        {
            _raster.Paint(_canvas.Drawn);
            _canvas.Drawn.Clear();
            _changed = true;
        }
        return _flying || _changed || _texture is not null;
    }

    // The ship's star (null outside systems) and its planet's name ("" at none).
    private (Star? Star, string Planet) Place(ShipSnapshot me)
    {
        if (me.SystemStar is not int number || number < 0 || number >= _map.Stars.Count)
            return (null, "");
        var star = _map.Stars[number];
        return (star, (me.InnerPlanet ?? me.OrbitPlanet) is int p ? _names!.PlanetName(star, p) : "");
    }

    private bool _flying;   // whether the boxes are drawn as the ship goes, not left as they were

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
            if (Place(me) is not ({ } star, var name))
                view = FlightView.None;
            else
            {
                universe = (star.X, star.Y);
                cluster = _names!.Cluster(star);
                planet = name;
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
        Box(SisBoxes.TitleRect);
        Box(SisBoxes.MessageRect);
        // The status area's message box: the flight panel's own shows the date elsewhere.
        if (_flying && !StatusCovered)
            Box(SisBoxes.StatusRect);
        // The message box's flash (the star map's search): half again as bright every other sixteenth of a second.
        if (_flying && _boxes?.Flash is { } f && Now / FlashTicks % 2 == 0)
        {
            var r = new Rect2(f.X, f.Y, f.W, f.H);
            DrawTextureRectRegion(_texture, new Rect2(r.Position * SisScreen.Scale, r.Size * SisScreen.Scale), r, new Color(1.5f, 1.5f, 1.5f));
        }
    }

    // A box of UQM's screen, in its place.
    private void Box(URect box)
    {
        var r = new Rect2(box.X, box.Y, box.W, box.H);
        DrawTextureRectRegion(_texture!, new Rect2(r.Position * SisScreen.Scale, r.Size * SisScreen.Scale), r);
    }
}
