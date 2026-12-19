// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/sis.c DrawSISMessageEx's
// width check; src/uqm/units.h's SIS message box), Copyright Paul Reiche,
// Fred Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Presentation;

/// <summary>The star map's words as its boxes measure them (stage 6b item 3; the drawing is item 5's).</summary>
public static class StarMapText
{
    /// <summary>SIS_MESSAGE_WIDTH: the message box less its border.</summary>
    public const int SisMessageWidth = UqmCanvas.SisScreenWidth - 57 - 12 - 2;

    /// <summary>
    /// Whether a text fits the SIS message box in its editing state
    /// (DrawSISMessageEx with a cursor or a matched part): the tiny font's
    /// TextRect width (with its delta array: the whole text), from 3 pixels
    /// in and with 2 to spare, short of the box's width. A text that
    /// doesn't fit isn't drawn, and the star search refuses it.
    /// </summary>
    public static Func<string, bool> MessageFits(UqmFont tiny) => text =>
    {
        var rect = tiny.TextRectDeltas(text);
        return (rect.Drawn ? rect.Width : 0) + 3 + 2 < SisMessageWidth;
    };
}
