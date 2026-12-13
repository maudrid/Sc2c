// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/restart.c
// DrawRestartMenuGraphic and DrawRestartMenu; src/uqm/confirm.c
// DoPopupWindow and DrawConfirmationWindow; src/libs/graphics/widgets.c
// DrawLabelAsWindow and Widget_HeightLabel), Copyright Paul Reiche, Fred
// Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Session;
using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>
/// The main menu's words and boxes as UQM draws them, in the 320 by 240
/// screen's pixels (stage 6a item 5): the version in TinyFont at the
/// bottom right (DrawRestartMenuGraphic), a popup (DoPopupWindow's
/// DrawLabelAsWindow: StarConFont, black on the shadowed box) and New
/// Game's choice box, drawn as "Really Quit?" is (DrawConfirmationWindow).
/// The picture and its lit entries are the content's
/// (<see cref="PictureResource"/>: frame 0 the menu, centred; frames 1 to 5
/// the lit words at their hot spots, laid over it as a plain lit frame
/// until the visual-fidelity pass ports the flash overlay's fade).
/// </summary>
public sealed class MainMenuDrawing
{
    /// <summary>The menu's picture (RESTART_PMAP_ANIM) and the title (TITLE_ANIM).</summary>
    public const string PictureResource = "graphics.newgame", TitleResource = "graphics.title";

    /// <summary>
    /// The version drawn at the bottom right: UQM 0.8.0's, "v%d.%d.%d%s"
    /// with UQM_MAJOR_VERSION 0, UQM_MINOR_VERSION 8, UQM_PATCH_VERSION 0
    /// and no extra: the picture, the content and the game played are UQM
    /// 0.8.0's (the port has no version of its own).
    /// </summary>
    public const string Version = "v0.8.0";

    /// <summary>The longest line a popup takes before the port wraps it (DrawLabelAsWindow's box is 6 a character and 16 more: 48 fill the screen).</summary>
    public const int PopupLineChars = 48;

    /// <summary>WIDGET_DIALOG_TEXT_COLOR and WHITE_COLOR.</summary>
    public static readonly Rgb DialogText = Rgb.From15(0, 0, 0), White = Rgb.From15(0x1F, 0x1F, 0x1F);

    public MainMenuDrawing(UqmFont starCon, UqmFont tiny) => (StarCon, Tiny) = (starCon, tiny);

    public UqmFont StarCon { get; }
    public UqmFont Tiny { get; }

    /// <summary>The picture's frame for the lit entry (DrawRestartMenu: NewState + 1).</summary>
    public static int LitFrame(MainMenuItem item) => (int)item + 1;

    /// <summary>The version, right-aligned at (SCREEN_WIDTH - 3, SCREEN_HEIGHT - 2) in white.</summary>
    public DrawnText VersionText() =>
        new(Tiny, Tiny.Layout(Version, UqmCanvas.ScreenWidth - 3, UqmCanvas.ScreenHeight - 2, TextAlign.Right), White);

    /// <summary>A popup's lines: split at line breaks, each wrapped at a space before <see cref="PopupLineChars"/> characters (the port's: UQM's are short enough).</summary>
    public static IReadOnlyList<string> PopupLines(string message)
    {
        var lines = new List<string>();
        foreach (var given in message.Split('\n'))
        {
            string rest = given;
            while (rest.Length > PopupLineChars)
            {
                int cut = rest.LastIndexOf(' ', PopupLineChars);
                if (cut <= 0)
                    cut = PopupLineChars;
                lines.Add(rest[..cut]);
                rest = rest[cut..].TrimStart(' ');
            }
            lines.Add(rest);
        }
        return lines;
    }

    /// <summary>
    /// DoPopupWindow's box (DrawLabelAsWindow): 8 a line and 16 more high,
    /// 6 a character of the longest line and 16 more wide, in the screen's
    /// middle; each line centred, the first baseline 16 below the top, 8
    /// apart, in StarConFont, black.
    /// </summary>
    public DrawnMenu Popup(string message)
    {
        var lines = PopupLines(message);
        int h = lines.Count * 8 + 16;
        int w = lines.Max(l => l.EnumerateRunes().Count()) * 6 + 16;   // utf8StringCount: characters, not pixels
        int x = (UqmCanvas.ScreenWidth - w) >> 1, y = (UqmCanvas.ScreenHeight - h) >> 1;
        var rects = OrbitScreenText.ShadowedBox(x, y, w, h, OrbitScreenText.ShadowBoxBackground, OrbitScreenText.ShadowBoxDark,
            OrbitScreenText.ShadowBoxMedium);
        var texts = new List<DrawnText>();
        int by = y + 16;
        foreach (var line in lines)
        {
            texts.Add(new DrawnText(StarCon, StarCon.Layout(line, x + (w >> 1), by, TextAlign.Center), DialogText));
            by += 8;
        }
        return new DrawnMenu(rects, texts);
    }

    /// <summary>
    /// New Game's choice (the port's: host a new game or join a friend's),
    /// as DrawConfirmationWindow draws "Really Quit?": the shadowed box in
    /// the screen's middle, CONFIRM_WIN_WIDTH wide or as wide as its words
    /// and 16 more, CONFIRM_WIN_HEIGHT high; the question centred in
    /// StarConFont 8 below its top, Host and Join 10 below that at its
    /// width's quarter and three quarters, the one lit in the highlight
    /// colour.
    /// </summary>
    public DrawnMenu NewGameChoice(bool joinLit)
    {
        int words = StarCon.Width(MainMenu.ChoiceQuestion);
        int w = Math.Max(OrbitScreenText.ConfirmWidth, words + 16), h = OrbitScreenText.ConfirmHeight;
        int x = (UqmCanvas.ScreenWidth - w) >> 1, y = (UqmCanvas.ScreenHeight - h) >> 1;
        var rects = OrbitScreenText.ShadowedBox(x, y, w, h, OrbitScreenText.ShadowBoxBackground, OrbitScreenText.ShadowBoxDark,
            OrbitScreenText.ShadowBoxMedium);
        int bx = x + (w >> 1), by = y + 8;
        var texts = new List<DrawnText>
        {
            new(StarCon, StarCon.Layout(MainMenu.ChoiceQuestion, bx, by, TextAlign.Center), OrbitScreenText.ConfirmText),
            new(StarCon, StarCon.Layout(MainMenu.ChoiceHost, x + (w >> 2), by + 10, TextAlign.Center),
                joinLit ? OrbitScreenText.ConfirmText : OrbitScreenText.ConfirmHighlight),
            new(StarCon, StarCon.Layout(MainMenu.ChoiceJoin, x + (w >> 2) + (w >> 1), by + 10, TextAlign.Center),
                joinLit ? OrbitScreenText.ConfirmHighlight : OrbitScreenText.ConfirmText),
        };
        return new DrawnMenu(rects, texts);
    }
}
