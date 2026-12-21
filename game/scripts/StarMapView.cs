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
using Crateris.Core.Hyperspace;
using Crateris.Core.Session;
using Crateris.Core.Story;
using Crateris.Core.Systems;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The star map in the game (stage 6b item 7): UQM's map drawn over the
/// space window as it asks (<see cref="PlayerStarMap.TakePaints"/>, painted
/// by <see cref="StarMapDrawing"/> on UQM's screen, <see cref="ScreenRaster"/>,
/// kept between frames) at the system screen's scale, and over it the
/// others on the map (co-op rule 11: the other players, wrecks, containers
/// and battles, <see cref="StarMapScreen.Targets"/>) marked and labelled as
/// the edge markers are, an arrow at the edge for one off the map's
/// display. The map's keys, frames and readout are the session's
/// (<see cref="PlayerSession.StarMap"/>); this only draws.
/// </summary>
public partial class StarMapView : Node2D
{
    private UqmCanvas? _canvas;
    private ScreenRaster? _raster;
    private StarMapDrawing? _drawing;
    private StarMapScreen? _model;
    private ImageTexture? _texture;
    private SpriteImage[] _misc = Array.Empty<SpriteImage>();
    private UqmFont? _tiny;
    private IReadOnlyList<Rgb?> _colors = Array.Empty<Rgb?>();
    private Func<int, string> _labels = i => "";
    private StarMap? _stars;
    private bool _changed;

    public StarMapView() => TextureFilter = TextureFilterEnum.Nearest;

    /// <summary>The player whose map is drawn (the game's, as it changes).</summary>
    public Func<PlayerSession?>? Player { get; set; }

    /// <summary>
    /// The content: graphics.miscdata's frames (the cursor, the flash, the
    /// stars), the tiny font, the races' sphere colours (races.json's
    /// RACE_COLORS) and labels (each race's ship's race strings' second).
    /// </summary>
    public void UseContent(ContentPackage content, AnimationSheets sheets, StoryRules? rules, Crateris.Core.Combat.ShipDescriptions ships,
        StarMap stars)
    {
        var maps = new ColorMaps();
        maps.Set(BinaryTable.Load(content, "colortable.main")[0]);
        var misc = SpriteSheet.Load(sheets, StarMapDrawing.Sheet);
        _misc = Enumerable.Range(0, misc.Count).Select(i => misc.Render(i, maps)).ToArray();
        _tiny = UqmFont.Load(content, "font.tiny");
        _stars = stars;
        _colors = rules?.Fleets.Select(f => f.Color is { } c ? new Rgb(c.R, c.G, c.B) : (Rgb?)null).ToList() ?? new List<Rgb?>();
        var labels = new Dictionary<int, string>();
        _labels = race =>
        {
            if (labels.TryGetValue(race, out var label))
                return label;
            label = "";
            try
            {
                if (rules is not null && race >= 0 && race < rules.RaceShips.Count
                    && ships[rules.RaceShips[race].Ship].RaceStrings is { } id && StringTable.Load(content, id) is { Count: > 1 } table)
                    label = table[1];   // DrawStarMap's race_strings, 1
            }
            catch (Exception e) when (e is KeyNotFoundException or ContentPackageException)
            {
            }
            return labels[race] = label;
        };
        _canvas = new UqmCanvas(s => s == StarMapDrawing.Sheet ? _misc.Length : throw new KeyNotFoundException(s), (s, i) =>
        {
            var f = Frame(s, i);
            return new URect(-f.HotSpotX, -f.HotSpotY, f.Width, f.Height);
        }, new Dictionary<string, int> { ["tiny"] = _tiny.Leading });
        _raster = new ScreenRaster(Frame, _ => _tiny);
    }

    private SpriteImage Frame(string sheet, int i) => sheet == StarMapDrawing.Sheet && _misc.Length > 0
        ? _misc[(int)((uint)i % (uint)_misc.Length)]
        : throw new KeyNotFoundException($"no star map frame {sheet} {i}");

    public override void _Process(double delta)
    {
        // What the map asked to be drawn this frame (its frames ran in the session's Advance, before this): painted,
        // or, headless or without the content, dropped.
        if (Player?.Invoke() is not { StarMap: { } map })
            return;
        var paints = map.TakePaints();
        if (_canvas is null || _raster is null || _tiny is null || _stars is null)
            return;
        if (!ReferenceEquals(_model, map.Screen))
        {
            _model = map.Screen;
            _drawing = new StarMapDrawing(_canvas, map.Screen, _stars, _colors, _labels, _tiny);
        }
        _drawing!.Spheres = map.Spheres;
        if (paints.Count > 0)
        {
            _drawing.Paint(paints);
            _raster.Paint(_canvas.Drawn);
            _canvas.Drawn.Clear();
            _changed = true;
        }
        if (_changed)
        {
            using var image = Image.CreateFromData(ScreenRaster.Width, ScreenRaster.Height, false, Image.Format.Rgba8, _raster.Rgba);
            if (_texture is null)
                _texture = ImageTexture.CreateFromImage(image);
            else
                _texture.Update(image);
            _changed = false;
        }
        QueueRedraw();   // the others move on the map as the world runs
    }

    public override void _Draw()
    {
        if (_texture is null || Player?.Invoke() is not { StarMap: { } map })
            return;
        // The space window, where UQM's map is drawn, at the system screen's place and scale.
        var r = new Rect2(UqmCanvas.SisOrgX, UqmCanvas.SisOrgY, UqmCanvas.SisScreenWidth, UqmCanvas.SisScreenHeight);
        DrawTextureRectRegion(_texture, new Rect2(Vector2.Zero, r.Size * SisScreen.Scale), r);
        if (map.Walking)
            return;   // the others come with the map itself, after the spheres' walk
        // The others on the map (co-op rule 11): a mark at each one on the display, an arrow at the edge for one off
        // it, each labelled as the edge markers are.
        var model = map.Screen;
        var marks = new List<MarkerTarget>();
        foreach (var t in model.Targets)
        {
            double x = model.UniverseToDisplayX(t.X) + 0.5, y = model.UniverseToDisplayY(t.Y) + 0.5;
            var kind = t.Kind switch
            {
                StarMapTargetKind.Wreck => MarkerKind.Wreck,
                StarMapTargetKind.Container => MarkerKind.Container,
                StarMapTargetKind.Battle => MarkerKind.Battle,
                _ => MarkerKind.Player,
            };
            bool chosen = model.Chosen?.Key == t.Key;
            if (x >= 0 && x < UqmCanvas.SisScreenWidth && y >= 0 && y < UqmCanvas.SisScreenHeight)
            {
                var at = new Vector2((float)x, (float)y) * SisScreen.Scale;
                var color = SisScreen.MarkerColor(kind);
                DrawColoredPolygon(new[] { at + new Vector2(0, -4), at + new Vector2(4, 0), at + new Vector2(0, 4), at + new Vector2(-4, 0) },
                    chosen ? Colors.White : color);
            }
            marks.Add(new MarkerTarget(kind, t.Label, x, y, false));
        }
        SisScreen.EdgeMarkers(this, marks);
    }
}
