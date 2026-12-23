// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using Crateris.Core.Content;
using Crateris.Core.Session;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// UQM's screen round the space window, beneath every view: the frame and,
/// at its right, the status area with this player's ship and the date
/// (<see cref="FlightPanel"/>), painted (<see cref="ScreenRaster"/>) when
/// it changes. The views draw their parts of the screen over it: the space
/// window, the title and message boxes, the menus, the radar.
/// </summary>
public partial class FlightPanelView : Node2D
{
    private readonly Func<(UqmCanvas Canvas, ScreenRaster Raster, StarbaseScreens Screens, GameStrings Strings)?> _newArea;
    private readonly Func<string, int> _raceIndex;
    private FlightPanel? _panel;
    private UqmCanvas? _canvas;
    private ScreenRaster? _raster;
    private ImageTexture? _texture;

    /// <param name="newArea">A screen of its own to draw on (<see cref="StarbaseScreenView.NewStatusArea"/>), null without the content.</param>
    /// <param name="raceIndex">A race's number, by its name.</param>
    public FlightPanelView(Func<(UqmCanvas, ScreenRaster, StarbaseScreens, GameStrings)?> newArea, Func<string, int> raceIndex)
    {
        _newArea = newArea;
        _raceIndex = raceIndex;
        TextureFilter = TextureFilterEnum.Nearest;
        Position = SisScreen.ScreenAt;
    }

    public FlightPanelView() : this(() => null, _ => -1)
    {
    }

    /// <summary>The screens it's shown on: those in the space window; the starbase's and the battle's draw the whole screen themselves.</summary>
    public static bool On(PlayerScreen screen) => screen is PlayerScreen.Hyperspace or PlayerScreen.System or PlayerScreen.Orbit
        or PlayerScreen.Planetside or PlayerScreen.Comm or PlayerScreen.Encounter or PlayerScreen.BattleWon;

    /// <summary>The content is here, or another game: the screen is drawn afresh.</summary>
    public void Reset()
    {
        _panel = null;
        _texture = null;
        if (_newArea() is not { } area)
            return;
        (_canvas, _raster) = (area.Canvas, area.Raster);
        _panel = new FlightPanel(area.Canvas, area.Screens, area.Strings, _raceIndex);
    }

    /// <summary>The player's ship as their snapshot has it, with the crew still to board its lander (<see cref="OrbitView.CrewToBoard"/>): whether there's anything to show.</summary>
    public bool Show(PlayerSession player, int crewToBoard)
    {
        if (!On(player.Screen))
            return false;
        if (_panel is not null && player.Snapshot is { } snapshot && player.Me is { } me
            && _panel.Frame(me, snapshot.Month, snapshot.Day, snapshot.Year, crewToBoard))
        {
            _raster!.Paint(_canvas!.Drawn);
            _canvas.Drawn.Clear();
            using var image = Image.CreateFromData(ScreenRaster.Width, ScreenRaster.Height, false, Image.Format.Rgba8, _raster.Rgba);
            if (_texture is null)
                _texture = ImageTexture.CreateFromImage(image);
            else
                _texture.Update(image);
            QueueRedraw();
        }
        return _texture is not null;
    }

    public override void _Draw()
    {
        if (_texture is not null)
            DrawTextureRect(_texture, new Rect2(Vector2.Zero, new Vector2(ScreenRaster.Width, ScreenRaster.Height) * SisScreen.Scale), false);
    }
}
