// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/credits.c:
// Credits_MakeTransFrame, Credits_RenderTextFrame's drawing,
// RenderCreditsScreen), Copyright Paul Reiche, Fred Ford and Toys for
// Bob, Inc. 1992-2002, and the UQM contributors, under the GNU GPL 2 or
// later.

using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>
/// The credits' picture (the endgame plan's item 10), as credits.c draws
/// it: each text frame its lines in white (CREDITS_TEXT_COLOR) on black
/// that its stamp leaves out (Credits_MakeTransFrame's transparent colour),
/// and the screen the background with the frames stamped over it at their
/// heights; while the out-takes run their window is cut out of it
/// (TRANS_COLOR), left transparent (alpha 0) here for the talk's window
/// drawn under it to show through.
/// </summary>
public sealed class CreditsScreen
{
    private static readonly Rgb TextColor = new(0xFF, 0xFF, 0xFF);

    private readonly SpriteImage _background;
    private readonly Dictionary<int, byte[]> _frames = new();
    private CreditsPicture? _drawn;

    public CreditsScreen(SpriteImage background) => _background = background;

    /// <summary>The screen, 320 by 240, RGBA row by row.</summary>
    public byte[] Rgba { get; } = new byte[Credits.Width * Credits.Height * 4];

    /// <summary>
    /// The screen showing <paramref name="picture"/>; whether it changed.
    /// The frames scrolled off are forgotten.
    /// </summary>
    public bool Show(CreditsPicture picture)
    {
        if (ReferenceEquals(picture, _drawn))
            return false;
        _drawn = picture;
        // The background, at 0, 0 (its hot spot left out, as credits.c stamps it at the origin).
        Array.Clear(Rgba);
        for (int y = 0; y < Math.Min(Credits.Height, _background.Height); ++y)
            Array.Copy(_background.Rgba, y * _background.Width * 4, Rgba, y * Credits.Width * 4,
                Math.Min(Credits.Width, _background.Width) * 4);
        for (int i = 3; i < Rgba.Length; i += 4)
            Rgba[i] = 255;
        foreach (var (frame, top) in picture.Frames)
            Stamp(frame, top);
        if (picture.Hole is { } h)
            for (int y = Math.Max(0, h.Y); y < Math.Min(Credits.Height, h.Y + h.H); ++y)
                for (int x = Math.Max(0, h.X); x < Math.Min(Credits.Width, h.X + h.W); ++x)
                    Rgba[(y * Credits.Width + x) * 4 + 3] = 0;
        var shown = picture.Frames.Select(f => f.Frame.Id).ToHashSet();
        foreach (int id in _frames.Keys.Where(id => !shown.Contains(id)).ToList())
            _frames.Remove(id);
        return true;
    }

    // A frame stamped: its pixels that aren't its transparent black.
    private void Stamp(CreditsFrame frame, int top)
    {
        if (frame.Lines.Count == 0)
            return;   // the first, fake frame (and none with no lines) draws nothing
        var pixels = Frame(frame);
        for (int y = 0; y < frame.Height; ++y)
        {
            int sy = top + y;
            if (sy < 0 || sy >= Credits.Height)
                continue;
            for (int x = 0; x < Math.Min(frame.Width, Credits.Width); ++x)
            {
                int o = (y * frame.Width + x) * 4;
                if (pixels[o] == 0 && pixels[o + 1] == 0 && pixels[o + 2] == 0)
                    continue;
                int t = (sy * Credits.Width + x) * 4;
                (Rgba[t], Rgba[t + 1], Rgba[t + 2]) = (pixels[o], pixels[o + 1], pixels[o + 2]);
            }
        }
    }

    // A frame's pixels: its lines drawn in white on black, the font's glyphs blended onto it (font_DrawText), drawn
    // a screen's height at a time.
    private byte[] Frame(CreditsFrame frame)
    {
        if (_frames.TryGetValue(frame.Id, out var pixels))
            return pixels;
        pixels = new byte[frame.Width * frame.Height * 4];
        for (int top = 0; top < frame.Height; top += ScreenRaster.Height)
        {
            var raster = new ScreenRaster((_, _) => throw new InvalidOperationException(), _ => throw new InvalidOperationException());
            int rows = Math.Min(ScreenRaster.Height, frame.Height - top);
            var clip = new URect(0, 0, Math.Min(frame.Width, ScreenRaster.Width), rows);
            foreach (var l in frame.Lines)
                raster.PaintText(l.Font, l.Text, l.X, l.Y - top, l.Align, TextColor, clip);
            for (int y = 0; y < rows; ++y)
                Array.Copy(raster.Rgba, y * ScreenRaster.Width * 4, pixels, (top + y) * frame.Width * 4,
                    Math.Min(frame.Width, ScreenRaster.Width) * 4);
        }
        _frames[frame.Id] = pixels;
        return pixels;
    }
}
