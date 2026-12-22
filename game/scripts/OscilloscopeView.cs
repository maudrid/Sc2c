// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.Collections.Generic;
using Crateris.Core.Audio;
using Crateris.Core.Content;
using Crateris.Presentation;
using Godot;
using Rgb = Crateris.Core.Systems.Rgb;

namespace Crateris.Game;

/// <summary>
/// The oscilloscope (stage 6c item 8, question 32): UQM's in the radar's box
/// of the status area while the communication screen is up, drawn 32 times a
/// second (OSCILLOSCOPE_RATE) from the sound as it plays (<see cref="Source"/>:
/// the talk's speech, or its music without the voices), as
/// <see cref="OscilloscopeDrawing"/> draws it on UQM's screen
/// (<see cref="ScreenRaster"/>), at the system screen's scale. It stands
/// still while the host has the game paused.
/// </summary>
public partial class OscilloscopeView : Node2D
{
    /// <summary>Fills the samples with the sound playing, one a column; false with nothing playing.</summary>
    public delegate bool SoundSource(Span<int> samples);

    private readonly Oscilloscope _scope = new();
    private UqmCanvas? _canvas;
    private ScreenRaster? _raster;
    private ImageTexture? _texture;
    private Rgb _color;
    private int[] _samples = Array.Empty<int>();
    private int _height;
    private long _next;

    public OscilloscopeView() => TextureFilter = TextureFilterEnum.Nearest;

    public SoundSource? Source { get; set; }

    public bool Paused { get; set; }

    /// <summary>The content: graphics.activity's picture of it.</summary>
    public void UseContent(ContentPackage content, AnimationSheets sheets)
    {
        var maps = new ColorMaps();
        maps.Set(BinaryTable.Load(content, "colortable.main")[0]);
        var picture = SpriteSheet.Load(sheets, OscilloscopeDrawing.Sheet).Render(OscilloscopeDrawing.Frame, maps);
        _color = OscilloscopeDrawing.ColorOf(picture);
        (int width, _height) = OscilloscopeDrawing.SizeOf(picture);
        _samples = new int[width];
        _canvas = new UqmCanvas(_ => OscilloscopeDrawing.Frame + 1,
            (_, _) => new URect(-picture.HotSpotX, -picture.HotSpotY, picture.Width, picture.Height), new Dictionary<string, int>());
        _raster = new ScreenRaster((_, _) => picture, _ => throw new InvalidOperationException("the oscilloscope draws no text"));
    }

    public override void _Process(double delta)
    {
        if (!Visible || _canvas is null || _raster is null)
            return;
        long now = (long)(Time.GetTicksMsec() * 840 / 1000);
        if (now < _next || (Paused && _texture is not null))
            return;
        _next = now + OscilloscopeDrawing.Ticks;
        OscilloscopeDrawing.Draw(_canvas, Source?.Invoke(_samples) == true ? _scope.Graph(_samples, _height) : null, _color);
        _raster.Paint(_canvas.Drawn);
        _canvas.Drawn.Clear();
        using var image = Image.CreateFromData(ScreenRaster.Width, ScreenRaster.Height, false, Image.Format.Rgba8, _raster.Rgba);
        if (_texture is null)
            _texture = ImageTexture.CreateFromImage(image);
        else
            _texture.Update(image);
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
