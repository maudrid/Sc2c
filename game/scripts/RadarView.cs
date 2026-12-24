// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.Collections.Generic;
using System.Linq;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Session;
using Crateris.Core.World;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The radar (stage 6b item 8; co-op rule 13): UQM's radar in its box in
/// the status area, where the flight menu's box is drawn while it's open,
/// in hyperspace and QuasiSpace while this player's menu is closed
/// (<see cref="PlayerSession.RadarShown"/>), drawn each frame from their
/// own ship in their snapshot (<see cref="Radar.SceneOf"/>: the stars, the
/// portals, the encounters they see, the others) by <see cref="Radar"/> on
/// UQM's screen (<see cref="ScreenRaster"/>) and shown at the system
/// screen's scale. The blips are graphics.ambient's frames in hyperspace's
/// colour map, or QuasiSpace's there (LoadHyperspace's SetColorMap).
/// </summary>
public partial class RadarView : Node2D
{
    private readonly StarMap _map;
    private Radar? _radar;
    private UqmCanvas? _canvas;
    private ScreenRaster? _raster;
    private ImageTexture? _texture;
    private SpriteImage[] _hyper = Array.Empty<SpriteImage>(), _quasi = Array.Empty<SpriteImage>();
    private bool _quasiNow, _changed;
    private List<UqmDraw> _last = new();

    /// <param name="map">The stars.</param>
    public RadarView(StarMap map)
    {
        _map = map;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public RadarView() : this(null!)
    {
    }

    /// <summary>The story's ARILOU_SPACE_COUNTER in a snapshot (the Arilou's portal open while it's up), 0 without the story.</summary>
    public Func<WorldSnapshot?, int>? ArilouCounter { get; set; }

    /// <summary>The content: graphics.ambient's frames in hyperspace's and QuasiSpace's colour maps.</summary>
    public void UseContent(ContentPackage content, AnimationSheets sheets)
    {
        var maps = new ColorMaps();
        maps.Set(BinaryTable.Load(content, "colortable.main")[0]);
        maps.Set(BinaryTable.Load(content, "colortable.hyperspace")[0]);
        var quasiMaps = maps.Clone();
        quasiMaps.Set(BinaryTable.Load(content, "colortable.quasispace")[0]);
        var ambient = SpriteSheet.Load(sheets, Radar.Sheet);
        _hyper = Enumerable.Range(0, ambient.Count).Select(i => ambient.Render(i, maps)).ToArray();
        _quasi = Enumerable.Range(0, ambient.Count).Select(i => ambient.Render(i, quasiMaps)).ToArray();
        _radar = new Radar(_map);
        _canvas = new UqmCanvas(s => s == Radar.Sheet ? _hyper.Length : throw new KeyNotFoundException(s), (s, i) =>
        {
            var f = Frame(s, i);
            return new URect(-f.HotSpotX, -f.HotSpotY, f.Width, f.Height);
        }, new Dictionary<string, int>());
        _raster = new ScreenRaster(Frame, _ => throw new InvalidOperationException("the radar draws no text"));
    }

    private SpriteImage Frame(string sheet, int i)
    {
        var frames = _quasiNow ? _quasi : _hyper;
        return sheet == Radar.Sheet && frames.Length > 0
            ? frames[(int)((uint)i % (uint)frames.Length)]
            : throw new KeyNotFoundException($"no radar frame {sheet} {i}");
    }

    /// <summary>This player's radar this frame, as their ship stands in the snapshot: whether it's shown.</summary>
    public bool Show(PlayerSession player)
    {
        if (_radar is null || _canvas is null || _raster is null || !player.RadarShown || player.FlightSnapshot is not { } snapshot
            || snapshot.Ships.FirstOrDefault(s => s.Id == player.PlayerId) is not { } me || HyperspaceView.ScreenPlace(me, player.FlightEntries) is not { } place)
            return false;
        var (logX, logY, quasi) = place;
        var scene = Radar.SceneOf(snapshot, me.Id, logX, logY, quasi, _map, ArilouCounter?.Invoke(snapshot) ?? 0);
        _radar.Draw(_canvas, scene);
        // Painted only when it differs from the last frame's (the blips move a pixel every few frames).
        if (quasi != _quasiNow || !_canvas.Drawn.SequenceEqual(_last))
        {
            _quasiNow = quasi;
            _raster.Paint(_canvas.Drawn);
            _last = _canvas.Drawn.ToList();
            _changed = true;
        }
        _canvas.Drawn.Clear();
        return true;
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
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_texture is null)
            return;
        var r = new Rect2(UqmCanvas.RadarX, UqmCanvas.RadarY, UqmCanvas.RadarWidth, UqmCanvas.RadarHeight);
        DrawTextureRectRegion(_texture, new Rect2(Vector2.Zero, r.Size * SisScreen.Scale), r);
    }
}
