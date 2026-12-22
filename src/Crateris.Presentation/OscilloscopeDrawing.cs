// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/oscill.c), Copyright Paul
// Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM
// contributors, under the GNU GPL 2 or later.

using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>
/// The communication screen's oscilloscope (stage 6c item 8, question 32),
/// as oscill.c draws it in the radar's box: its picture (graphics.activity's
/// frame 9), and over it the curve (<see cref="Core.Audio.Oscilloscope"/>),
/// a line from each column to the next in the colour of the picture's
/// middle pixel; with nothing playing, the picture alone.
/// </summary>
public static class OscilloscopeDrawing
{
    public const string Sheet = "graphics.activity";
    public const int Frame = 9;

    /// <summary>OSCILLOSCOPE_RATE: how often it's drawn, in ticks (ONE_SECOND / 32).</summary>
    public const int Ticks = 840 / 32;

    /// <summary>scopeSize: the curve's columns and height, the picture's less its border.</summary>
    public static (int Width, int Height) SizeOf(SpriteImage picture) => (picture.Width - 2, picture.Height - 2);

    /// <summary>scopeColor: the picture's middle pixel's, opaque.</summary>
    public static Rgb ColorOf(SpriteImage picture)
    {
        int at = (picture.Height / 2 * picture.Width + picture.Width / 2) * 4;
        return new Rgb(picture.Rgba[at], picture.Rgba[at + 1], picture.Rgba[at + 2]);
    }

    /// <summary>DrawOscilloscope: the curve null when nothing plays.</summary>
    public static void Draw(UqmCanvas c, byte[]? curve, Rgb color)
    {
        var old = c.SetContext(c.Radar);
        c.Stamp(Sheet, Frame, 0, 0);
        if (curve is not null)
        {
            c.SetForeground(color);
            for (int i = 0; i < curve.Length - 1; ++i)
                c.Line(i + 1, curve[i] + 1, i + 2, curve[i + 1] + 1);
        }
        c.SetContext(old);
    }
}
