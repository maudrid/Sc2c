// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Collections.Generic;
using System.Linq;
using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Melee;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// Super Melee on the screen (stage 6d item 7): UQM's whole 320 by 240
/// screen, as large as the window lets it be in whole pixels, black round
/// it, as the main menu's (<see cref="MainMenuView"/>), whichever of its
/// screens is up (<see cref="MeleeScreen"/>), under its fades
/// (<see cref="MeleeHost.Black"/>). Its last picture stays once Super Melee
/// is left, for the main menu to fade out (<see cref="Close"/> takes it
/// away). A headless run draws nothing.
/// </summary>
public partial class MeleeView : Node2D
{
    private AnimationSheets? _sheets;
    private ShipDescriptions? _ships;
    private ContentPackage? _content;
    private GameStrings? _strings;
    private BattleSprites? _battle;
    private readonly ColorMaps _maps = new();
    private readonly Dictionary<string, UqmFont> _fonts = new();
    private readonly Dictionary<string, SpriteSheet> _loaded = new();
    private readonly Dictionary<(string, int), SpriteImage> _frames = new();
    private readonly Dictionary<string, StringTable?> _raceStrings = new();
    private MeleeHost? _melee;
    private ImageTexture? _texture;
    private int _painted;
    private float _black;

    public MeleeView() => TextureFilter = TextureFilterEnum.Nearest;

    /// <summary>The melee's screen, while it's up; null in a headless run.</summary>
    public MeleeScreen? Screen { get; private set; }

    /// <summary>The content: the fonts and strings; the battle's sprites, drawn already for the battle's own view; the rest as they're needed.</summary>
    public void UseContent(ContentPackage content, AnimationSheets sheets, ShipDescriptions ships, BattleSprites battle)
    {
        (_content, _sheets, _ships, _battle) = (content, sheets, ships, battle);
        _maps.Set(BinaryTable.Load(content, "colortable.main")[0]);
        _strings = GameStrings.Load(content);
        foreach (var f in new[] { "starcon", "tiny", "micro" })
            _fonts[f] = UqmFont.Load(content, "font." + f);
    }

    private SpriteSheet Sheet(string id) =>
        _loaded.TryGetValue(id, out var sheet) ? sheet : _loaded[id] = SpriteSheet.Load(_sheets!, id);

    private int Count(string sheet) => _battle!.Has(sheet) ? _battle.Count(sheet) : Sheet(sheet).Count;

    private SpriteImage Image(string sheet, int index)
    {
        if (_battle!.Has(sheet))
            return _battle.Image(sheet, index);
        if (!_frames.TryGetValue((sheet, index), out var image))
            _frames[(sheet, index)] = image = Sheet(sheet).Render(index, _maps);
        return image;
    }

    private string RaceString(ShipDescription d, int index)
    {
        if (!_raceStrings.TryGetValue(d.Id, out var table))
            _raceStrings[d.Id] = table = d.RaceStrings is { } id ? StringTable.Load(_content!, id) : null;
        return table is not null && index >= 0 && index < table.Count ? table[index] : "";
    }

    private UqmCanvas Canvas() => new(Count, (sheet, i) =>
    {
        var f = Image(sheet, i);
        return new URect(-f.HotSpotX, -f.HotSpotY, f.Width, f.Height);
    }, _fonts.ToDictionary(f => f.Key, f => f.Value.Leading));

    /// <summary>A melee, before its first turn: its screen from now on (nothing without the content's pictures: headless).</summary>
    public void Open(MeleeHost melee)
    {
        Close();
        if (_sheets is null)
            return;
        _melee = melee;
        Screen = new MeleeScreen(melee, Canvas, new ScreenRaster(Image, f => _fonts[f]), _ships!, _strings!, f => _fonts[f], RaceString);
        _painted = -1;
    }

    /// <summary>The screen as the melee stands, each frame it's on.</summary>
    public void Follow()
    {
        if (Screen is null || _melee is null)
            return;
        Screen.FollowPause();
        if (Screen.Painted != _painted)
        {
            _painted = Screen.Painted;
            using var image = Godot.Image.CreateFromData(ScreenRaster.Width, ScreenRaster.Height, false, Godot.Image.Format.Rgba8, Screen.Raster.Rgba);
            if (_texture is null)
                _texture = ImageTexture.CreateFromImage(image);
            else
                _texture.Update(image);
        }
        _black = (float)_melee.Black;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>The melee's last picture put away.</summary>
    public void Close()
    {
        (Screen, _melee, _texture) = (null, null, null);
        Visible = false;
    }

    public override void _Draw()
    {
        var size = GetViewportRect().Size;
        DrawRect(new Rect2(Vector2.Zero, size), Colors.Black);
        if (_texture is null)
            return;
        float px = Mathf.Max(1, Mathf.Floor(Mathf.Min(size.X / UqmCanvas.ScreenWidth, size.Y / UqmCanvas.ScreenHeight)));
        var screen = new Vector2(UqmCanvas.ScreenWidth, UqmCanvas.ScreenHeight) * px;
        var at = new Rect2(((size - screen) / 2).Floor(), screen);
        DrawTextureRect(_texture, at, false);
        if (_black > 0)
            DrawRect(at, new Color(0, 0, 0, _black));
    }
}
