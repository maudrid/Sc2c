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
using System.Collections.Generic;
using System.Linq;
using Crateris.Core.Content;
using Crateris.Core.World;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The save/load screen (stage 6a item 2) over the space window, as UQM's
/// PickGame draws it there (<see cref="SaveScreenDrawing"/>): the calls
/// painted onto UQM's 320 by 240 screen (<see cref="ScreenRaster"/>), of
/// which the space window is shown at the system screen's scale, with the
/// flashing highlight on the name being typed (brighter by half every other
/// sixteenth of a second, as UQM's flashes). Each player's own (the stage 6
/// plan's rule 6): the host's for now (rule 1).
/// </summary>
public partial class SaveScreenView : Node2D
{
    private const long FlashTicks = 840 / 16;   // ONE_SECOND / 16: on, then off
    private static readonly URect Window = new(UqmCanvas.SisOrgX, UqmCanvas.SisOrgY, UqmCanvas.SisScreenWidth, UqmCanvas.SisScreenHeight);

    private AnimationSheets? _sheets;
    private ColorMaps? _main;
    private readonly Dictionary<string, UqmFont> _fonts = new();
    private readonly Dictionary<string, SpriteSheet> _loaded = new();
    private readonly Dictionary<(string, int), SpriteImage> _frames = new();
    private ScreenRaster? _raster;
    private ImageTexture? _texture;
    private bool _changed;
    private int _painted;

    public SaveScreenView() => TextureFilter = TextureFilterEnum.Nearest;

    /// <summary>The game's strings (null without the content).</summary>
    public GameStrings? Strings { get; private set; }

    /// <summary>The joystick alphabet (text.joyalpha), for naming.</summary>
    public JoystickAlphabet? Joystick { get; private set; }

    /// <summary>The screen up (null: none).</summary>
    public SaveScreenDrawing? Screen { get; private set; }

    /// <summary>The scale the space window is shown at.</summary>
    public float WindowScale { get; set; } = 3f;

    private static long Now => (long)(Time.GetTicksMsec() * 840 / 1000);

    /// <summary>The content: the screen's sheets, the fonts, the game's strings and the joystick alphabet.</summary>
    public void UseContent(ContentPackage content, AnimationSheets sheets)
    {
        _sheets = sheets;
        _main = new ColorMaps();
        _main.Set(BinaryTable.Load(content, "colortable.main")[0]);
        Strings = GameStrings.Load(content);
        foreach (var f in new[] { "starcon", "tiny", "micro" })
            _fonts[f] = UqmFont.Load(content, "font." + f);
        var joy = StringTable.Load(content, "text.joyalpha");
        Joystick = JoystickAlphabet.Of(Enumerable.Range(0, joy.Count).Select(i => joy[i]).ToList());
    }

    private SpriteSheet Sheet(string id)
    {
        if (!_loaded.TryGetValue(id, out var sheet))
            _loaded[id] = sheet = SpriteSheet.Load(_sheets!, id);
        return sheet;
    }

    private SpriteImage Frame(string sheet, int index)
    {
        if (!_frames.TryGetValue((sheet, index), out var image))
            _frames[(sheet, index)] = image = Sheet(sheet).Render(index, _main!);
        return image;
    }

    /// <summary>A font by name (starcon, tiny, micro).</summary>
    public UqmFont Font(string name) => _fonts[name];

    /// <summary>A canvas to draw a screen on (null without the content).</summary>
    public UqmCanvas? NewCanvas() => _sheets is null ? null
        : new UqmCanvas(s => Sheet(s).Count, (s, i) =>
        {
            var f = Frame(s, i);
            return new URect(-f.HotSpotX, -f.HotSpotY, f.Width, f.Height);
        }, _fonts.ToDictionary(f => f.Key, f => f.Value.Leading));

    /// <summary>The screen opened (already drawn on its canvas): shown, its drawing painted as it goes.</summary>
    public void Open(SaveScreenDrawing screen)
    {
        Screen = screen;
        _raster = new ScreenRaster(Frame, f => _fonts[f]);
        _painted = 0;
        Visible = true;
        Paint();
    }

    /// <summary>The screen gone: nothing shown.</summary>
    public void Close()
    {
        Screen = null;
        _raster = null;
        Visible = false;
    }

    /// <summary>What the screen drew since last painted, painted.</summary>
    public void Paint()
    {
        if (Screen is null || _raster is null)
            return;
        var drawn = Screen.Drawn;
        if (drawn.Count == _painted)
            return;
        try
        {
            _raster.Paint(drawn.Skip(_painted));
        }
        catch (Exception e)
        {
            GD.PrintErr($"The save/load screen couldn't be painted: {e.Message}");
        }
        _painted = drawn.Count;
        _changed = true;
    }

    public override void _Process(double delta)
    {
        if (!Visible || _raster is null)
            return;
        Paint();
        if (_changed)
        {
            using var image = Image.CreateFromData(ScreenRaster.Width, ScreenRaster.Height, false, Image.Format.Rgba8, _raster.Rgba);
            if (_texture is null)
                _texture = ImageTexture.CreateFromImage(image);
            else
                _texture.Update(image);
            _changed = false;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        var size = new Vector2(Window.W, Window.H) * WindowScale;
        DrawRect(new Rect2(Vector2.Zero, size), Colors.Black);
        if (_texture is null || Screen is null)
            return;
        DrawTextureRectRegion(_texture, new Rect2(Vector2.Zero, size), new Rect2(Window.X, Window.Y, Window.W, Window.H));
        // SetFlashRect's highlight: half again as bright (merge factors 3 / 2), then as drawn, a sixteenth of a second each.
        if (Screen.Flash is { } f && Now / FlashTicks % 2 == 0)
        {
            var r = new Rect2(f.X, f.Y, f.W, f.H);
            DrawTextureRectRegion(_texture, new Rect2((r.Position - new Vector2(Window.X, Window.Y)) * WindowScale, r.Size * WindowScale), r,
                new Color(1.5f, 1.5f, 1.5f));
        }
    }
}
