// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/confirm.c), Copyright the
// UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;

namespace Crateris.Presentation;

/// <summary>Super Melee's "Really Quit?" (DrawConfirmationWindow), in the middle of the screen: over the setup screen, the picks and the battle.</summary>
internal static class QuitConfirmDrawing
{
    private const int W = OrbitScreenText.ConfirmWidth, H = OrbitScreenText.ConfirmHeight;
    private const int X = (UqmCanvas.ScreenWidth - W) >> 1, Y = (UqmCanvas.ScreenHeight - H) >> 1;

    /// <summary>What's kept of the screen under it, the box and its shadow (DoConfirmExit's SaveContextFrame).</summary>
    public static readonly URect Kept = new(X - 2, Y - 2, W + 4, H + 4);

    /// <summary>The box with the answer lit, in the canvas's context.</summary>
    public static void Draw(UqmCanvas c, Func<int, string> gameString, bool yes)
    {
        foreach (var r in OrbitScreenText.ShadowedBox(X, Y, W, H, OrbitScreenText.ShadowBoxBackground,
                     OrbitScreenText.ShadowBoxDark, OrbitScreenText.ShadowBoxMedium))
        {
            c.SetForeground(r.Color);
            c.FillRect(new URect(r.X, r.Y, r.Width, r.Height));
        }
        c.SetFont("starcon");
        c.SetForeground(OrbitScreenText.ConfirmText);
        c.Text(X + (W >> 1), Y + 8, TextAlign.Center, gameString(GameStrings.QuitMenuBase));   // "Really Quit?"
        c.SetForeground(yes ? OrbitScreenText.ConfirmHighlight : OrbitScreenText.ConfirmText);
        c.Text(X + (W >> 2), Y + 18, TextAlign.Center, gameString(GameStrings.QuitMenuBase + 1));   // "Yes"
        c.SetForeground(yes ? OrbitScreenText.ConfirmText : OrbitScreenText.ConfirmHighlight);
        c.Text(X + (W >> 2) + (W >> 1), Y + 18, TextAlign.Center, gameString(GameStrings.QuitMenuBase + 2));   // "No"
    }
}
