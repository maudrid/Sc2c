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
using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Session;
using Crateris.Core.World;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The battle (stage 4a item 12): UQM's whole screen, the space window and
/// the status panel, as <see cref="BattleScreen"/> draws each frame the
/// host sends, painted by <see cref="ScreenRaster"/> from the battle's
/// sprites (<see cref="BattleSprites"/>, made as the content is opened).
/// The status panel is drawn incrementally, as UQM's is, so the raster is
/// kept from frame to frame. A battle frame already drawn (the host's
/// pause sends the same one again) draws nothing new.
/// </summary>
public partial class BattleScreenView : Node2D
{
    /// <summary>The screen's scale, as the starbase's.</summary>
    public const float Px = StarbaseScreenView.Px;

    public static readonly Vector2 Size = new Vector2(ScreenRaster.Width, ScreenRaster.Height) * Px;

    private BattleSprites? _sprites;
    private ShipDescriptions? _ships;
    private ContentPackage? _content;
    private readonly Dictionary<string, UqmFont> _fonts = new();
    private readonly Dictionary<string, StringTable?> _raceStrings = new();
    private BattleScreen? _screen;
    private BattleLooks? _looks;
    private UqmCanvas? _canvas;
    private ScreenRaster? _raster;
    private ImageTexture? _texture;
    private long _frame = -1;

    public BattleScreenView() => TextureFilter = TextureFilterEnum.Nearest;

    /// <summary>The content: every battle sprite drawn up front, the fonts, the ships' race strings.</summary>
    public void UseContent(ContentPackage content, AnimationSheets sheets, ShipDescriptions ships, PlanetTypes planets)
    {
        _content = content;
        _ships = ships;
        _sprites = new BattleSprites(content, sheets, BattleKit.Fighters(ships), planets, SystemSprites.GroupSheets(ships));
        _raceStrings.Clear();
        _looks = new BattleLooks(ships, GameStrings.Load(content), RaceString);
        foreach (var f in new[] { "starcon", "tiny" })
            _fonts[f] = UqmFont.Load(content, "font." + f);
        Reset();
    }

    private void Reset()
    {
        _screen = null;
        _raster = null;
        _frame = -1;
        _drawn = null;
    }

    /// <summary>The battle's sprites, once the content is read (Super Melee's screen has the same).</summary>
    public BattleSprites? Sprites => _sprites;

    /// <summary>Whether the screen couldn't be drawn (its content broken): the message strip says so then, and the debug text has the battle in words.</summary>
    public bool Broken { get; private set; }

    private string RaceString(ShipDescription d, int index)
    {
        if (!_raceStrings.TryGetValue(d.Id, out var table))
            _raceStrings[d.Id] = table = d.RaceStrings is { } id && _content is not null ? StringTable.Load(_content, id) : null;
        return table is not null && index >= 0 && index < table.Count ? table[index] : "";
    }

    /// <summary>
    /// A race ship's small icon (its status icons' frame 0, as the pick
    /// screen and the roster show a fleet ship) and its race's name (its
    /// race strings' 1, as its status panel shows it), for a battle's
    /// marker (stage 4b item 10); null without the content or for a ship
    /// not known.
    /// </summary>
    public (SpriteImage Icon, string Name)? RaceLook(string ship)
    {
        if (_sprites is null || _ships is null)
            return null;
        try
        {
            var d = _ships[ship];
            return d.Graphics.Icons is { } icons ? (_sprites.Image(icons, 0), RaceString(d, 1)) : null;
        }
        catch (Exception e) when (e is KeyNotFoundException or ContentPackageException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>
    /// A race ship's melee icon, frame 1 (spawn_ip_group: a system's group
    /// as it's drawn there, stage 3b-1 item 11); null without the content
    /// or for a ship not known.
    /// </summary>
    public SpriteImage? GroupIcon(string ship)
    {
        if (_sprites is null || _ships is null)
            return null;
        try
        {
            return _ships[ship].Graphics.MeleeIcon is { } melee ? _sprites.Image(melee, SystemSprites.GroupIconFrame) : null;
        }
        catch (Exception e) when (e is KeyNotFoundException or ContentPackageException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>Draws the player's battle as the host last sent it, if it's a frame not drawn yet: whether it's shown.</summary>
    public bool Show(PlayerSession player)
    {
        if (_sprites is null || Broken || player.Battle is not { } battle || player.Snapshot is not { } snapshot)
            return false;
        if (snapshot.Frame == _frame && _screen is not null)
            return true;   // no new snapshot yet
        try
        {
            if (_screen is null)
            {
                _canvas = new UqmCanvas(_sprites.Count, (sheet, i) =>
                {
                    var f = _sprites.Image(sheet, i);
                    return new URect(-f.HotSpotX, -f.HotSpotY, f.Width, f.Height);
                }, _fonts.ToDictionary(f => f.Key, f => f.Value.Leading));
                _looks!.Snapshot = player.Snapshot;
                _screen = new BattleScreen(_canvas, _looks.StatusShip, _looks);
            }
            _looks!.Snapshot = snapshot;
            var space = _screen.Frame(battle, player.PlayerId, BattleSpace.SizeOf);
            _frame = snapshot.Frame;
            _drawn = battle;
            if (space is null)
                return true;   // the battle's frame already drawn: the host's pause holds it
            if (_screen.Fresh || _raster is null)
                _raster = new ScreenRaster(_sprites.Image, f => _fonts[f]);
            _raster.Paint(space);
            _raster.Paint(_screen.Status);
            _screen.Status.Clear();
            using var image = Image.CreateFromData(ScreenRaster.Width, ScreenRaster.Height, false, Image.Format.Rgba8, _raster.Rgba);
            if (_texture is null)
                _texture = ImageTexture.CreateFromImage(image);
            else
                _texture.Update(image);
            QueueRedraw();
            return true;
        }
        catch (Exception e) when (e is KeyNotFoundException or ContentPackageException or InvalidOperationException or IndexOutOfRangeException)
        {
            GD.PrintErr($"The battle couldn't be drawn: {e.Message}");
            Broken = true;
            Reset();
            return false;
        }
    }

    // The battle last drawn, for the sounds' places (stage 6c item 6).
    private BattleSnapshot? _drawn;

    /// <summary>
    /// Where a battle's sound is for this player (stage 6c item 6, for a
    /// positional effect): <see cref="BattleView.SoundPlace"/> by this
    /// screen's camera, the view of the frame the cue's place is in; null
    /// for one not placed (straight ahead: <c>EffectMix.Ahead</c>), or with
    /// nothing of that battle drawn.
    /// </summary>
    public (int X, int Y)? SoundPlace(SoundCue cue)
    {
        if (_screen is null || _drawn is not { } b || b.Id != cue.Battle)
            return null;
        return _screen.View.SoundPlace(cue, b.Width, b.Height);
    }

    /// <summary>Where an element of the battle last drawn is now for this player (by its number), null if it isn't in it.</summary>
    public (int X, int Y)? ElementPlace(int id)
    {
        if (_screen is null || _drawn is not { } b || id == 0)
            return null;
        foreach (var e in b.Elements)
            if (e.Id == id)
                return _screen.View.ElementPlace(e, b.Width, b.Height);
        return null;
    }

    /// <summary>The battle's screen is put away (another screen is up): the next battle starts afresh.</summary>
    public void Leave()
    {
        if (_screen is not null)
            Reset();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Colors.Black);
        if (_texture is null || _screen is null)
            return;
        DrawTextureRect(_texture, new Rect2(Vector2.Zero, Size), false);
        // The pick screen's highlight (SetFlashRect): half again as bright, then as drawn, a sixteenth of a second each.
        if (_screen.PickFlash is { } f && (long)(Time.GetTicksMsec() * 16 / 1000) % 2 == 0)
        {
            var r = new Rect2(f.X, f.Y, f.W, f.H);
            DrawTextureRectRegion(_texture, new Rect2(r.Position * Px, r.Size * Px), r, new Color(1.5f, 1.5f, 1.5f));
        }
    }

    public override void _Process(double delta)
    {
        if (Visible && _screen?.PickFlash is not null)
            QueueRedraw();   // the highlight flashes on the clock
    }
}
