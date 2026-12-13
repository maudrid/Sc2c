// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/cnctdlg.c DrawConnectDialog,
// MCD_DrawMenuScreen, MCD_DrawButton and MCD_DrawTextEntry), Copyright
// Michael Martin 2006 and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Core.Session;
using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>
/// The join screen (stage 6a item 6) as UQM draws its netplay connect
/// dialog (cnctdlg.c), in the 320 by 240 screen's pixels: the shadowed box,
/// MCD_WIDTH by MCD_HEIGHT in the screen's middle; its lines from 10 in and
/// 18 down, 16 apart (each a line of 8 and 8 between); a text entry's
/// category at the left in PlayerFont and its text centred on the screen,
/// both lit while it has the focus; being typed in, the text left at 90 in
/// on a lit box with the cursor in white, as MCD_DrawTextEntry has it; a
/// button's name centred in StarConFont, lit with the focus. The words
/// are the game strings UQM's dialog uses, but "Name", the port's line.
/// A popup over it (a problem, "Connecting to ...", a refusal) is the main
/// menu's (<see cref="MainMenuDrawing.Popup"/>).
/// </summary>
public sealed class JoinScreenDrawing
{
    /// <summary>MCD_WIDTH and MCD_HEIGHT.</summary>
    public const int Width = 260, Height = 110;

    /// <summary>The box's corner (in the screen's middle).</summary>
    public const int BoxX = (UqmCanvas.ScreenWidth - Width) >> 1, BoxY = (UqmCanvas.ScreenHeight - Height) >> 1;

    /// <summary>Widget_HeightOneLine, and the 8 MCD_DrawMenuScreen leaves between lines.</summary>
    public const int LineHeight = 8, LineGap = 8;

    /// <summary>A text entry's text being typed in starts this far right of the line's left (x + 90).</summary>
    public const int EditX = 90;

    /// <summary>BOX_VERT_OFFSET.</summary>
    private const int BoxVertOffset = 2;

    /// <summary>The game strings' numbers of UQM's words, from NETMELEE_STRING_BASE: Connect, Cancel, Host, Port.</summary>
    public const int ConnectString = 19, CancelString = 21, HostString = 22, PortString = 23;

    /// <summary>MENU_CURSOR_COLOR (WHITE_COLOR).</summary>
    public static readonly Rgb Cursor = Rgb.From15(0x1F, 0x1F, 0x1F);

    private readonly Func<int, string>? _gameString;

    /// <param name="player">PlayerFont (font.player): the text entries'.</param>
    /// <param name="starCon">StarConFont: the buttons'.</param>
    /// <param name="gameString">GAME_STRING, for UQM's words (none: the port's copies of them, <see cref="JoinScreen"/>'s).</param>
    public JoinScreenDrawing(UqmFont player, UqmFont starCon, Func<int, string>? gameString = null) =>
        (Player, StarCon, _gameString) = (player, starCon, gameString);

    public UqmFont Player { get; }
    public UqmFont StarCon { get; }

    /// <summary>A line's words: UQM's game string for its four, the port's "Name".</summary>
    public string Label(JoinWidget widget) => _gameString is { } gs && widget switch
    {
        JoinWidget.Host => (int?)HostString,
        JoinWidget.Port => PortString,
        JoinWidget.Connect => ConnectString,
        JoinWidget.Cancel => CancelString,
        _ => null,
    } is int n ? gs(GameStrings.NetMeleeBase + n) : JoinScreen.Label(widget);

    /// <summary>A line's baseline (MCD_DrawMenuScreen: from the menu's y, 10 in, plus 8, then a line and a gap each).</summary>
    public static int LineY(JoinWidget widget) => BoxY + 10 + LineGap + (int)widget * (LineHeight + LineGap);

    /// <summary>The dialog as it stands: the box, then each line (DrawConnectDialog).</summary>
    public DrawnMenu Dialog(JoinScreen screen)
    {
        var rects = OrbitScreenText.ShadowedBox(BoxX, BoxY, Width, Height, OrbitScreenText.ShadowBoxBackground,
            OrbitScreenText.ShadowBoxDark, OrbitScreenText.ShadowBoxMedium);
        var texts = new List<DrawnText>();
        int x = BoxX + 10;
        foreach (var w in JoinScreen.Widgets)
        {
            int y = LineY(w);
            bool focus = screen.Focus == w;
            var color = focus ? OrbitScreenText.ConfirmHighlight : OrbitScreenText.ConfirmText;
            if (screen.Value(w) is not { } value)
            {   // MCD_DrawButton: the name centred at 160 in StarConFont
                texts.Add(new DrawnText(StarCon, StarCon.Layout(Label(w), 160, y, TextAlign.Center), color));
                continue;
            }
            // MCD_DrawTextEntry: the category at the left in PlayerFont, then the text.
            texts.Add(new DrawnText(Player, Player.Layout(Label(w), x, y), color));
            if (screen.State == JoinState.Editing && focus && screen.Entry is { } entry)
                Editing(entry, x, y, rects, texts);
            else if (value.Length > 0)
                texts.Add(new DrawnText(Player, Player.Layout(value, 160, y, TextAlign.Center), color));
        }
        return new DrawnMenu(rects, texts);
    }

    // MCD_DrawTextEntry's editing state: the lit box, the cursor (a block over a character after a joystick change),
    // the text left at x + 90.
    private void Editing(Crateris.Core.World.TextEntry entry, int x, int y, List<DrawnRect> rects, List<DrawnText> texts)
    {
        int tx = x + EditX;
        int rx = tx - 1, ry = y - Player.Leading + BoxVertOffset;
        // r.extent.width = MCD_WIDTH - r.corner.x - 10: UQM takes the box's width less the screen's x (its quirk, kept).
        int rw = Width - rx - 10, rh = Player.Leading + 2;
        rects.Add(new DrawnRect(rx, ry, rw, rh, OrbitScreenText.ConfirmHighlight));
        string text = entry.Text;
        var (_, _, _, _, count, deltas) = Player.TextRectDeltas(text);
        int cx = rx, k = 0;
        for (int i = entry.Cursor; i > 0; --i)
            cx += k < deltas.Length ? deltas[k++] : 0;
        if (entry.Cursor < count)
            --cx;   // cursor mid-line
        int cw = 1;
        if (entry.JoystickMode && entry.Cursor != count)
            cw = (k < deltas.Length ? deltas[k] : 0) + (entry.Cursor + 1 == count ? 2 : 1);
        rects.Add(new DrawnRect(cx + 1, ry + 1, cw, rh - 2, Cursor));
        if (text.Length > 0)
            texts.Add(new DrawnText(Player, Player.Layout(text, tx, y), OrbitScreenText.ConfirmText));
    }
}
