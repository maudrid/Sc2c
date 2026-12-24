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
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The message strip at the window's foot, over the space window: what the
/// port has to say that UQM's screens have no place for
/// (<see cref="Crateris.Core.Session.PlayerSession.MessageLines"/>: the
/// connection, a gift, another player's report, a refusal, what the game
/// waits for). Short texts share a line, longer ones grow up from it; the
/// status area at the right is never covered.
/// </summary>
public partial class MessageStrip : Control
{
    private const int FontSize = 14, LineHeight = 18, MostLines = 14, Margin = 8;
    private IReadOnlyList<string> _lines = Array.Empty<string>();

    public MessageStrip()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <summary>Shows these texts, each on lines of its own; none hides the strip.</summary>
    public void Show(IReadOnlyList<string> lines)
    {
        lines = lines.Where(l => l != "").ToList();
        Visible = lines.Count > 0;
        if (lines.SequenceEqual(_lines))
            return;
        _lines = lines;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        float width = SisScreen.StatusAt.X - SisScreen.ScreenAt.X - 2 * Margin;
        float WidthOf(string s) => font.GetStringSize(s, HorizontalAlignment.Left, -1, FontSize).X;
        // Short ones share one line.
        string together = string.Join(" \u2022 ", _lines);
        var texts = !together.Contains('\n') && WidthOf(together) <= width ? new[] { together } : _lines;
        var wrapped = texts.SelectMany(l => GivingScreen.Wrap(l, MostLines, s => WidthOf(s) <= width)).TakeLast(MostLines).ToList();
        if (wrapped.Count == 0)
            return;
        float height = wrapped.Count * LineHeight + 4, top = SisScreen.Window.Y - height;
        DrawRect(new Rect2(SisScreen.ScreenAt.X, top, wrapped.Max(WidthOf) + 2 * Margin, height), new Color(0, 0, 0, 0.75f));
        for (int i = 0; i < wrapped.Count; ++i)
            DrawString(font, new Vector2(SisScreen.ScreenAt.X + Margin, top + 2 + i * LineHeight + 14), wrapped[i],
                HorizontalAlignment.Left, -1, FontSize, Colors.Khaki);
    }
}
