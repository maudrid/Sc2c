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
using Crateris.Core.Session;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The giving screen (stage 3a, items 9 and 11), while it's open: the box
/// <see cref="GivingScreen"/> lays out, painted by <see cref="ScreenRaster"/>
/// into the status area's part for it, where the Manifest's cargo display
/// and the minerals' count-down go, at the space screen's scale. Who it
/// gives to and the keys (<see cref="Words"/>) are in the message strip.
/// </summary>
public partial class GivingView : Node2D
{
    private AnimationSheets? _sheets;
    private ColorMaps? _maps;
    private GameStrings? _strings;
    private SpriteSheet? _icons;
    private readonly Dictionary<string, UqmFont> _fonts = new();
    private readonly Dictionary<int, SpriteImage> _frames = new();

    private ImageTexture? _texture;
    private List<UqmDraw>? _drawn;

    /// <summary>What the message strip says while it's open: who it gives to, and the keys.</summary>
    public IReadOnlyList<string> Words { get; private set; } = Array.Empty<string>();

    /// <summary>The keys, in the message strip.</summary>
    public const string Keys = "Up, down: the row. Left, right: who, how much (PgUp, PgDn: more). Enter: give. T, Esc, Backspace: close";

    public GivingView() => TextureFilter = TextureFilterEnum.Nearest;

    /// <summary>The content: the element icons, the fonts, the game's strings.</summary>
    public void UseContent(ContentPackage content, AnimationSheets sheets)
    {
        _sheets = sheets;
        _maps = new ColorMaps();
        _maps.Set(BinaryTable.Load(content, "colortable.main")[0]);
        _strings = GameStrings.Load(content);
        _icons = null;   // drawn afresh from this content
        _frames.Clear();
        _drawn = null;
        Broken = false;
        foreach (var f in new[] { "starcon", "tiny" })
            _fonts[f] = UqmFont.Load(content, "font." + f);
    }

    private SpriteImage Frame(int index)
    {
        _icons ??= SpriteSheet.Load(_sheets!, MineralSelling.IconSheet);
        index %= _icons.Count;
        if (!_frames.TryGetValue(index, out var image))
            _frames[index] = image = _icons.Render(index, _maps!);
        return image;
    }

    /// <summary>Whether the screen couldn't be drawn: it's closed whenever it opens, with a notice.</summary>
    public bool Broken { get; private set; }

    /// <summary>
    /// Shows the player's giving screen as it stands, or nothing if it's
    /// closed (or the content isn't loaded): whether it's shown.
    /// </summary>
    public bool Show(PlayerSession player)
    {
        if (player.Trade is not { } trade || _sheets is null)
        {
            if (_drawn is not null)
            {
                _drawn = null;
                QueueRedraw();
            }
            return false;
        }
        var shown = trade.Follow(player.Snapshot, player.PlayerId);
        string to = To(shown);
        Words = new[] { to, Keys };
        try
        {
            var canvas = new UqmCanvas(_ => { Frame(0); return _icons!.Count; }, (_, i) =>
            {
                var f = Frame(i);
                return new URect(-f.HotSpotX, -f.HotSpotY, f.Width, f.Height);
            }, _fonts.ToDictionary(f => f.Key, f => f.Value.Leading));
            GivingScreen.Draw(canvas, shown, i => _strings![i], _fonts["tiny"].Width);
            if (_drawn is not null && _drawn.SequenceEqual(canvas.Drawn))
                return true;
            _drawn = canvas.Drawn;
            var raster = new ScreenRaster((_, i) => Frame(i), f => _fonts[f]);
            raster.Paint(_drawn);
            using var image = Image.CreateFromData(ScreenRaster.Width, ScreenRaster.Height, false, Image.Format.Rgba8, raster.Rgba);
            if (_texture is null)
                _texture = ImageTexture.CreateFromImage(image);
            else
                _texture.Update(image);
            QueueRedraw();
            return true;
        }
        catch (Exception e)
        {
            GD.PrintErr($"The giving screen couldn't be drawn: {e.Message}");
            _sheets = null;   // not tried again: the game closes it (Broken)
            Broken = true;
            _drawn = null;
            QueueRedraw();
            return false;
        }
    }

    /// <summary>
    /// Who it gives to, in words: where they are, what can go to them
    /// there (cargo only within a system, fuel only close by) and the room
    /// in their tanks for fuel.
    /// </summary>
    public static string To(TradeShown shown)
    {
        if (shown.To is null)
            return "There's no one else here.";
        string tanks = shown.TankRoom is int room ? $" Their tanks have room for {room} units of fuel." : "";
        return shown.Here ? $"To {shown.ToName}, in this system.{tanks}"
            : shown.Near ? $"To {shown.ToName}, close by: no cargo, as cargo goes only within a system.{tanks}"
            : $"To {shown.ToName}: resource units and credits only; fuel goes only to a player close by, cargo only within a system.";
    }

    public override void _Draw()
    {
        if (_drawn is null || _texture is null)
            return;
        var area = GivingScreen.Area;
        var source = new Rect2(area.X, area.Y, area.W, area.H);
        DrawTextureRectRegion(_texture, new Rect2(Vector2.Zero, source.Size * SisScreen.Scale), source);
    }



}
