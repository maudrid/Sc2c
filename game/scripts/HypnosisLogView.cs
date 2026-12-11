// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The hypnotised player's screen while their ship is on its journey to
/// the Ur-Quan (the owner's decision of 2026-11-29, stage 3c item 10): the
/// whole window black, and on UQM's 320 x 240 screen three times its size
/// in the middle, the captain's log (<see cref="CaptainsLogScreen"/>) in
/// the player's font, an entry added below the others as each comes. Over
/// the screen fade, under the game over and the pause.
/// </summary>
public partial class HypnosisLogView : Node2D
{
    /// <summary>UQM's pixels to the window's.</summary>
    public const float PixelScale = 3f;

    private UqmFont? _font;
    private int _entries = -1;

    /// <summary>The window's size, which the black covers (as it is now: audit finding F38).</summary>
    public Vector2 Size => GetViewportRect().Size;

    public override void _Ready() => GetViewport().SizeChanged += QueueRedraw;

    public HypnosisLogView() => TextureFilter = TextureFilterEnum.Nearest;

    /// <summary>The content: the player's font.</summary>
    public void UseContent(ContentPackage content) => _font = UqmFont.Load(content, "font." + CaptainsLogScreen.Font);

    /// <summary>Shows the log with that many entries.</summary>
    public void Show(int entries)
    {
        if (entries == _entries)
            return;
        _entries = entries;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Colors.Black);
        if (_font is null || _entries <= 0)
            return;
        var origin = (Size - new Vector2(CaptainsLogScreen.Width, CaptainsLogScreen.Height) * PixelScale) / 2;
        foreach (var text in CaptainsLogScreen.Layout(_font, _entries))
            UqmText.Draw(this, text, origin, PixelScale);
    }
}
