// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Follows The Ur-Quan Masters 0.8.0 (src/libs/graphics/cmap.c: the
// screen's fade, FadeScreen and GetFadeAmount; src/libs/graphics/sdl/
// sdl_common.c and the drawing queue: the extra screen, batching, the
// fade drawn over the screen), Copyright Paul Reiche, Fred Ford and Toys
// for Bob, Inc. 1992-2002, and the UQM contributors, under the GNU GPL 2
// or later.

using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>
/// The screen a slide show is shown on, painted from the player's calls
/// (<see cref="SlidePresentation.Calls"/>) as UQM's drawing queue paints
/// them: stamps (an ANI frame, the flagship's picture or its rotation, at
/// its graphic scale, nearest or bilinear), the cleared screen, lines,
/// the background saved to the extra screen and put back. Batched calls
/// show together when the batch ends (<see cref="Shown"/>). The fade
/// (FTB, FTC, FTW, Victory's) is cmap.c's: an amount from 0 (black)
/// through 255 (as drawn) to 510 (white), moving evenly over the fade's
/// ticks; a new fade starts from where the last one ends.
/// </summary>
public sealed class SlideScreen
{
    public const int Black = 0, Normal = 255, White = 510;

    private readonly ScreenRaster _raster;
    private readonly byte[] _extra = new byte[ScreenRaster.Width * ScreenRaster.Height * 4];
    private SpriteImage? _picture;
    private int _batch, _next;
    private int _fadeAmount = Normal, _fadeDelta;
    private long _fadeStart, _fadeInterval;

    /// <param name="aniFrame">An ANI file's frame as drawn, by path and index.</param>
    public SlideScreen(Func<string, int, SpriteImage> aniFrame)
    {
        _raster = new ScreenRaster((sheet, frame) => sheet == "" ? _picture! : aniFrame(sheet, frame), _ => null!);
        Shown = (byte[])_raster.Rgba.Clone();
    }

    /// <summary>The screen as drawn so far (RGBA, 320 by 240), batched calls included.</summary>
    public byte[] Drawn => _raster.Rgba;

    /// <summary>The screen as shown: the last picture outside a batch.</summary>
    public byte[] Shown { get; }

    /// <summary>Whether <see cref="Shown"/> changed since this was last cleared.</summary>
    public bool Changed { get; set; } = true;

    /// <summary>Paints the calls not painted yet.</summary>
    public void Follow(IReadOnlyList<SlideCall> calls)
    {
        for (; _next < calls.Count; ++_next)
            Paint(calls[_next]);
    }

    private static int I(object o) => (int)o;

    public void Paint(SlideCall c)
    {
        var a = c.Args;
        switch (c.Name)
        {
            case "stamp":
            {
                var clip = new URect(I(a[6]), I(a[7]), I(a[8]), I(a[9]));
                _picture = c.Picture;
                _raster.Paint(new UqmDraw(UqmDrawKind.Stamp, I(a[2]), I(a[3]), Sheet: c.Picture != null ? "" : c.Sheet,
                    Frame: I(a[1]), Clip: clip, Scale: I(a[4]), Bilinear: I(a[5]) == SlidePresentation.ScaleBilinear));
                _picture = null;
                break;
            }
            case "clear":
            {
                var r = new URect(I(a[0]), I(a[1]), I(a[2]), I(a[3]));
                _raster.Paint(new UqmDraw(UqmDrawKind.Clear, r.X, r.Y, r.W, r.H,
                    new Rgb((byte)I(a[4]), (byte)I(a[5]), (byte)I(a[6])), Clip: r));
                break;
            }
            case "line":
                _raster.Paint(new UqmDraw(UqmDrawKind.Line, I(a[0]), I(a[1]), I(a[2]), I(a[3]),
                    new Rgb((byte)I(a[4]), (byte)I(a[5]), (byte)I(a[6])), Clip: new URect(I(a[7]), I(a[8]), I(a[9]), I(a[10]))));
                break;
            case "savebg":
                Copy(_raster.Rgba, _extra, I(a[0]), I(a[1]), I(a[2]), I(a[3]));
                break;
            case "restbg":
                Copy(_extra, _raster.Rgba, I(a[0]), I(a[1]), I(a[2]), I(a[3]));
                break;
            case "batch":
                ++_batch;
                break;
            case "unbatch":
                if (_batch > 0)
                    --_batch;
                break;
            case "fade":
                FadeScreen((string)a[0], I(a[1]), c.Time);
                break;
        }
        if (_batch == 0 && c.Name is "stamp" or "clear" or "line" or "restbg" or "unbatch")
        {
            Array.Copy(_raster.Rgba, Shown, Shown.Length);
            Changed = true;
        }
    }

    // TFB_DrawScreen_Copy: a rectangle of one screen onto the other, within the screen.
    private static void Copy(byte[] from, byte[] to, int x, int y, int w, int h)
    {
        int x0 = Math.Max(0, x), y0 = Math.Max(0, y);
        int x1 = Math.Min(ScreenRaster.Width, x + w), y1 = Math.Min(ScreenRaster.Height, y + h);
        for (int py = y0; py < y1; ++py)
            if (x1 > x0)
                Array.Copy(from, (py * ScreenRaster.Width + x0) * 4, to, (py * ScreenRaster.Width + x0) * 4, (x1 - x0) * 4);
    }

    private void FadeScreen(string kind, int interval, long now)
    {
        int end = kind switch { "black" => Black, "white" => White, _ => Normal };
        if (_fadeInterval != 0)
        {
            // finishPendingFade: the last fade ends at once.
            _fadeAmount += _fadeDelta;
            _fadeInterval = 0;
        }
        if (interval <= 0)
        {
            _fadeAmount = end;
            _fadeInterval = 0;
        }
        else
        {
            _fadeInterval = interval;
            _fadeDelta = end - _fadeAmount;
            _fadeStart = now;
        }
    }

    /// <summary>GetFadeAmount at a time: 0 black, 255 as drawn, 510 white.</summary>
    public int FadeAmount(long now)
    {
        if (_fadeInterval == 0)
            return _fadeAmount;
        long elapsed = Math.Clamp(now - _fadeStart, 0, _fadeInterval);
        return _fadeAmount + (int)(_fadeDelta * elapsed / _fadeInterval);
    }

    /// <summary>The screen as it looks at a time: <see cref="Shown"/> with the fade over it.</summary>
    public byte[] Faded(long now)
    {
        var rgba = (byte[])Shown.Clone();
        int amount = FadeAmount(now);
        if (amount == Normal)
            return rgba;
        // The fade drawn over the screen: black at 255 - amount, or white at amount - 255.
        int alpha = amount < Normal ? Normal - amount : amount - Normal, over = amount < Normal ? 0 : 255;
        for (int i = 0; i < rgba.Length; i += 4)
            for (int k = 0; k < 3; ++k)
                rgba[i + k] = (byte)((over * alpha + rgba[i + k] * (255 - alpha) + 127) / 255);
        return rgba;
    }
}
