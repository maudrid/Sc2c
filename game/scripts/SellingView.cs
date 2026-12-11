// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.Collections.Generic;
using Crateris.Core.Comm;
using Crateris.Core.Content;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The allied commander buying the hold's minerals, on the seller's own
/// screen (stage 3a, item 11): UQM's SellMinerals counting the hold down
/// (<see cref="MineralSelling"/>) in the status area's part for it, left
/// of the communication screen where the orbit screen's cargo display
/// goes, the cargo display and the resource units below it, on the
/// client's clock. While it's up the player's keys are its own (any key
/// but F1 sells the rest at once, as with the lander report; UQM's sees
/// only the keys bound to its controls); once it's put away the commander's
/// reply plays. A count-down that can't be drawn is dropped, and the
/// reply plays at once.
/// </summary>
public partial class SellingView : Node2D
{
    private ContentPackage? _content;
    private AnimationSheets? _sheets;
    private ColorMaps? _maps;
    private GameStrings? _strings;
    private SpriteSheet? _icons;
    private readonly Dictionary<string, UqmFont> _fonts = new();
    private readonly Dictionary<int, SpriteImage> _frames = new();

    private MineralSelling? _selling;
    private ScreenRaster? _raster;
    private ImageTexture? _texture;
    private bool _changed;
    private string _counted = "";

    public SellingView() => TextureFilter = TextureFilterEnum.Nearest;

    /// <summary>The client's clock, in milliseconds (SDL_GetTicks').</summary>
    private static long Now => (long)Time.GetTicksMsec();

    /// <summary>The content: the element icons, the fonts, the game's strings.</summary>
    public void UseContent(ContentPackage content, AnimationSheets sheets)
    {
        _content = content;
        _sheets = sheets;
        _maps = new ColorMaps();
        _maps.Set(BinaryTable.Load(content, "colortable.main")[0]);
        _strings = GameStrings.Load(content);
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

    /// <summary>Whether the count-down is shown (the cargo display not yet put away): the reply's lines wait, and the keys are its.</summary>
    public bool Active => _selling is { Done: false };

    /// <summary>When the lines held for <paramref name="linesKey"/>'s count-down may play, in UQM's ticks: -1 while they wait; now if none held them.</summary>
    public long LinesFrom(string linesKey) =>
        _counted != linesKey || _selling is null ? (long)(Now * 840 / 1000)
        : _selling.Done ? _selling.DoneAt * 840 / 1000 : -1;

    /// <summary>Whether <see cref="Count"/> would start a count-down for these lines (not counted yet, the content loaded).</summary>
    public bool CanCount(string linesKey) => linesKey != _counted && _content is not null;

    /// <summary>
    /// The player's reply sold their minerals (<paramref name="sale"/>,
    /// with the lines it was for, <see cref="TalkView.LinesKey"/>): the
    /// hold is counted down, once for those lines. <paramref name="held"/>
    /// are the keys down as it starts (held, as UQM's input would see them).
    /// </summary>
    public void Count(MineralSale sale, string linesKey, IEnumerable<Key> held) =>
        Count(linesKey, held, canvas => new MineralSelling(canvas, sale, i => _strings![i], Now));

    /// <summary>
    /// The player's reply sold their bio data to the Melnorme (stage 3b-2
    /// item 4): counted down on the cargo display, once for those lines.
    /// </summary>
    public void Count(BioSale sale, string linesKey, IEnumerable<Key> held) =>
        Count(linesKey, held, canvas => new MineralSelling(canvas, sale, i => _strings![i], Now));

    private void Count(string linesKey, IEnumerable<Key> held, Func<UqmCanvas, MineralSelling> make)
    {
        if (!CanCount(linesKey))
            return;
        _counted = linesKey;
        try
        {
            var canvas = new UqmCanvas(_ => { Frame(0); return _icons!.Count; }, (_, i) =>
            {
                var f = Frame(i);
                return new URect(-f.HotSpotX, -f.HotSpotY, f.Width, f.Height);
            }, new Dictionary<string, int> { ["starcon"] = _fonts["starcon"].Leading, ["tiny"] = _fonts["tiny"].Leading });
            _selling = make(canvas);
            foreach (var key in held)
                _selling.Held((int)key);
            _raster = new ScreenRaster((_, i) => Frame(i), f => _fonts[f]);
            _raster.Paint(_selling.Backdrop);
            _changed = true;
        }
        catch (Exception e)
        {
            // Dropped, once for those lines: the reply plays at once.
            GD.PrintErr($"The minerals' count-down couldn't be drawn: {e.Message}");
            _selling = null;
            _raster = null;
        }
    }

    /// <summary>
    /// The talk shows <paramref name="linesKey"/>'s lines: a count-down for
    /// other lines (the talk moved on) is put away, keys and all.
    /// </summary>
    public void Follow(string linesKey)
    {
        if (Active && linesKey != _counted)
            Stop();
    }

    /// <summary>The talk is gone: the count-down with it (the next talk's sale counts afresh).</summary>
    public void Stop()
    {
        if (_selling is null && _counted == "")
            return;
        _selling = null;
        _raster = null;
        _counted = "";
        QueueRedraw();
    }

    /// <summary>A key went down (any key: UQM's AnyButtonPress).</summary>
    public void KeyDown(Key key) => _selling?.KeyDown(Now, (int)key);

    /// <summary>A key came up.</summary>
    public void KeyUp(Key key) => _selling?.KeyUp(Now, (int)key);

    /// <summary>The window lost the keyboard: every key let go.</summary>
    public void LetGo() => _selling?.LetGo(Now);

    public override void _Process(double delta)
    {
        if (_selling is null || _raster is null || _selling.Done)
            return;
        try
        {
            var drawn = _selling.Run(Now);
            foreach (var (_, call) in drawn)
                _raster.Paint(call);
            if (drawn.Count > 0)
                _changed = true;
        }
        catch (Exception e)
        {
            GD.PrintErr($"The minerals' count-down couldn't be drawn: {e.Message}");
            _raster = null;
            _selling = null;   // the lines play at once
            QueueRedraw();
            return;
        }
        if (_selling.Done)
        {
            QueueRedraw();   // put away
            return;
        }
        if (_changed)
        {
            using var image = Image.CreateFromData(ScreenRaster.Width, ScreenRaster.Height, false, Image.Format.Rgba8, _raster.Rgba);
            if (_texture is null)
                _texture = ImageTexture.CreateFromImage(image);
            else
                _texture.Update(image);
            _changed = false;
            QueueRedraw();
        }
    }

    private uint? _credits;
    private ImageTexture? _creditsTexture;

    /// <summary>Whether it shows anything: the count-down, or the credits' status message.</summary>
    public bool Showing => Active || _creditsTexture is not null;

    /// <summary>
    /// The talk shows the replier's Melnorme credits in the status area
    /// (the Melnorme's, SMM_CREDITS; stage 3b-2 item 4), or not (null): its
    /// status message, drawn while no count-down covers it.
    /// </summary>
    public void ShowCredits(uint? credits)
    {
        if (credits == _credits)
            return;
        _credits = credits;
        _creditsTexture = null;
        if (credits is uint c && _content is not null)
        {
            try
            {
                var canvas = new UqmCanvas(_ => 0, (_, _) => new URect(0, 0, 0, 0),
                    new Dictionary<string, int> { ["starcon"] = _fonts["starcon"].Leading, ["tiny"] = _fonts["tiny"].Leading });
                MineralSelling.CreditsMessage(canvas, c, i => _strings![i]);
                var raster = new ScreenRaster((_, i) => Frame(i), f => _fonts[f]);
                foreach (var call in canvas.Drawn)
                    raster.Paint(call);
                _creditsTexture = ImageTexture.CreateFromImage(
                    Image.CreateFromData(ScreenRaster.Width, ScreenRaster.Height, false, Image.Format.Rgba8, raster.Rgba));
            }
            catch (Exception e)
            {
                GD.PrintErr($"The credits couldn't be drawn: {e.Message}");
            }
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        // The status area's part for it, until it's put away; else the credits' message alone.
        var area = MineralSelling.Area;
        if (Active && _texture is not null)
        {
            var source = new Rect2(area.X, area.Y, area.W, area.H);
            DrawTextureRectRegion(_texture, new Rect2(Vector2.Zero, source.Size * SisScreen.Scale), source);
        }
        else if (_creditsTexture is not null)
        {
            var box = StarbaseScreens.StatusMessageRect;
            var source = new Rect2(area.X, box.Y, area.W, box.H);
            DrawTextureRectRegion(_creditsTexture,
                new Rect2(new Vector2(0, (box.Y - area.Y) * SisScreen.Scale), source.Size * SisScreen.Scale), source);
        }
    }
}
