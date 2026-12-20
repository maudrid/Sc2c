// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/sis.c: DrawSISTitle,
// DrawHyperCoords, DrawSISMessage, DrawSISMessageEx, DateToString,
// DrawStatusMessage, DrawAutoPilotMessage; units.h's boxes; colors.h's
// SIS_TITLE_*, SIS_MESSAGE_*, STATUS_MESSAGE_* and
// AUTOPILOT_COLOR_CYCLE_TABLE), Copyright Paul Reiche, Fred Ford and Toys
// for Bob, Inc. 1992-2002, and the UQM contributors, under the GNU GPL 2
// or later.

using System.Globalization;
using Crateris.Core.Content;
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>
/// The SIS boxes as sis.c draws them (stage 6b item 6): the title box
/// over the SIS window's right (the coordinates, a planet's name), the
/// message box beside it (the place's name, AUTO-PILOT, the star map's
/// readout and search), and the status area's message box (the date, the
/// map's fuel line, the starbase's resource units). Each draws through
/// <see cref="UqmCanvas"/> in the screen's coordinates, clearing its box
/// first, so a box shows what was last drawn in it.
/// </summary>
public static class SisBoxes
{
    private static Rgb C(int r, int g, int b) => Rgb.From15((byte)r, (byte)g, (byte)b);

    /// <summary>units.h: SIS_TITLE_BOX_WIDTH, SIS_TITLE_WIDTH, SIS_TITLE_HEIGHT, SIS_SPACER_BOX_WIDTH.</summary>
    public const int TitleBoxWidth = 57, TitleWidth = TitleBoxWidth - 2, TitleHeight = 8, SpacerBoxWidth = 12;

    /// <summary>units.h: SIS_MESSAGE_BOX_WIDTH, SIS_MESSAGE_WIDTH, SIS_MESSAGE_HEIGHT.</summary>
    public const int MessageBoxWidth = UqmCanvas.SisScreenWidth - TitleBoxWidth - SpacerBoxWidth,
        MessageWidth = MessageBoxWidth - 2, MessageHeight = TitleHeight;

    /// <summary>units.h: STATUS_MESSAGE_WIDTH, STATUS_MESSAGE_HEIGHT.</summary>
    public const int StatusWidth = UqmCanvas.StatusWidth - 4, StatusHeight = 7;

    /// <summary>The title box's inside, in the screen's pixels (DrawSISTitle's clip rectangle).</summary>
    public static readonly URect TitleRect = new(UqmCanvas.SisOrgX + UqmCanvas.SisScreenWidth - TitleBoxWidth + 1,
        UqmCanvas.SisOrgY - TitleHeight, TitleWidth, TitleHeight - 1);

    /// <summary>The message box's inside, in the screen's pixels (DrawSISMessageEx's clip rectangle; DSME_SETFR's flash).</summary>
    public static readonly URect MessageRect = new(UqmCanvas.SisOrgX + 1, UqmCanvas.SisOrgY - MessageHeight, MessageWidth,
        MessageHeight - 1);

    /// <summary>The status message box (GetStatusMessageRect), in the screen's pixels.</summary>
    public static readonly URect StatusRect = new(UqmCanvas.SpaceWidth + UqmCanvas.SafeX + 2, UqmCanvas.SafeY + 130,
        StatusWidth, StatusHeight);

    /// <summary>colors.h's SIS_TITLE_TEXT_COLOR and SIS_MESSAGE_TEXT_COLOR (the same).</summary>
    public static readonly Rgb TitleText = C(0x1B, 0x00, 0x1B), MessageText = C(0x1B, 0x00, 0x1B);

    /// <summary>colors.h's SIS_TITLE_BACKGROUND_COLOR and SIS_MESSAGE_BACKGROUND_COLOR.</summary>
    public static readonly Rgb TitleBack = C(0x00, 0x00, 0x14), MessageBack = C(0x00, 0x00, 0x14);

    /// <summary>colors.h's SIS_MESSAGE_EXTRA_TEXT_COLOR (the search's completion) and SIS_MESSAGE_CURSOR_COLOR.</summary>
    public static readonly Rgb MessageExtraText = C(0x12, 0x00, 0x12), MessageCursor = C(0, 0, 0);

    /// <summary>colors.h's STATUS_MESSAGE_TEXT_COLOR and STATUS_MESSAGE_BACKGROUND_COLOR.</summary>
    public static readonly Rgb StatusText = C(0x00, 0x10, 0x00), StatusBack = C(0x00, 0x08, 0x00);

    /// <summary>colors.h's AUTOPILOT_COLOR_CYCLE_TABLE: AUTO-PILOT's colours, a blink each.</summary>
    public static readonly Rgb[] AutopilotColors =
    {
        C(0x0A, 0x14, 0x18), C(0x06, 0x10, 0x16), C(0x03, 0x0E, 0x14), C(0x02, 0x0C, 0x11),
        C(0x01, 0x0B, 0x0F), C(0x01, 0x09, 0x0D), C(0x00, 0x07, 0x0B),
    };

    /// <summary>DrawSISTitle: the title box cleared and the text centred in it.</summary>
    public static void Title(UqmCanvas c, string text)
    {
        var old = c.SetContext(c.OffScreen);
        c.SetClipRect(TitleRect);
        c.SetFont("tiny");
        c.SetBackground(TitleBack);
        c.Clear();
        c.SetForeground(TitleText);
        c.Text(TitleWidth >> 1, TitleHeight - 2, TextAlign.Center, text);
        c.SetClipRect(null);
        c.SetContext(old);
    }

    /// <summary>DrawHyperCoords: the title box's "XXX.X : YYY.Y" for a universe point.</summary>
    public static void HyperCoords(UqmCanvas c, (short X, short Y) universe) => Title(c, Coordinates(universe));

    /// <summary>DrawHyperCoords' words (<see cref="StarMapScreen.Coordinates"/>).</summary>
    public static string Coordinates((short X, short Y) p) => StarMapScreen.Coordinates(p);

    /// <summary>
    /// DrawSISMessage (NULL)'s words, the place's own: a system's name in
    /// a system or at the last battle (<paramref name="cluster"/>,
    /// GetClusterName), "HyperSpace" or "QuasiSpace" in hyperspace, else
    /// nothing.
    /// </summary>
    public static string PlaceMessage(SisPlace place, string cluster, Func<int, string> gameString) => place switch
    {
        SisPlace.System or SisPlace.LastBattle => cluster,
        SisPlace.Hyperspace => gameString(GameStrings.NavigationBase),
        SisPlace.QuasiSpace => gameString(GameStrings.NavigationBase + 1),
        _ => "",
    };

    /// <summary>
    /// DrawSISMessage: the message box cleared and the text centred in it
    /// (DrawSISMessageEx's normal state), in its own colour or, with
    /// <paramref name="myColor"/> (DSME_MYCOLOR), the off-screen context's
    /// foreground as it stands.
    /// </summary>
    public static void Message(UqmCanvas c, string text, bool myColor = false)
    {
        URect? flash = null;
        MessageEx(c, null, text, -1, -1, SisMessageFlags.None, ref flash, myColor);
    }

    /// <summary>
    /// DrawSISMessageEx: with <paramref name="curPos"/> and
    /// <paramref name="exPos"/> both negative the normal state (the text
    /// centred); else the editing state (the star search): the text from 3
    /// pixels in, refused (false, nothing drawn) if it doesn't fit the box
    /// by the <paramref name="tiny"/> font's TextRect; the text cursor
    /// before character <paramref name="curPos"/> (a line, or with
    /// <see cref="SisMessageFlags.BlockCursor"/> the character's box), and
    /// from <paramref name="exPos"/> on the text in the completion's
    /// colour. <paramref name="flash"/> is the flashing highlight
    /// (SetFlashRect): <see cref="SisMessageFlags.ClearFlash"/> stops it
    /// before anything's drawn, <see cref="SisMessageFlags.SetFlash"/> sets
    /// it to the box once drawn.
    /// </summary>
    public static bool MessageEx(UqmCanvas c, UqmFont? tiny, string text, int curPos, int exPos, SisMessageFlags flags,
        ref URect? flash, bool myColor = false)
    {
        var old = c.SetContext(c.OffScreen);
        c.SetClipRect(MessageRect);
        c.SetBackground(MessageBack);
        if (!myColor)
            c.SetForeground(MessageText);
        c.SetFont("tiny");
        if ((flags & SisMessageFlags.ClearFlash) != 0)
            flash = null;
        const int baseY = MessageHeight - 2;
        if (curPos < 0 && exPos < 0)
        {   // normal state
            c.Clear();
            c.Text(MessageWidth >> 1, baseY, TextAlign.Center, text);
        }
        else
        {   // editing state
            if (tiny is null)
                throw new ArgumentNullException(nameof(tiny), "the editing state measures the text");
            var rect = tiny.TextRectDeltas(text);
            // TEXT.CharCount as TextRect leaves it: the characters, but ~0 (all) for an empty text.
            int charCount = text.Length == 0 ? 0xFFFF : rect.CharCount;
            int width = rect.Drawn ? rect.Width : 0;
            if (width + 3 + 2 >= MessageWidth)
            {   // doesn't fit: the change is refused
                c.SetClipRect(null);
                c.SetContext(old);
                return false;
            }
            c.Clear();
            var deltas = rect.Deltas;
            if (curPos >= 0 && curPos <= charCount)
            {   // the cursor
                int x = 3;   // TextRect's corner: the baseline's x, drawn or not
                for (int i = 0; i < curPos; ++i)
                    x += deltas[i];
                if (curPos < charCount)
                    --x;
                int w;
                if ((flags & SisMessageFlags.BlockCursor) != 0 && curPos >= deltas.Length)
                    w = 1;   // an empty text (the joystick's search emptied): UQM reads an unset delta there; the port a line
                else if ((flags & SisMessageFlags.BlockCursor) != 0)
                    w = curPos == charCount ? 1 : curPos + 1 == charCount ? deltas[curPos] + 2 : deltas[curPos] + 1;
                else
                    w = 1;
                c.SetForeground(MessageCursor);
                c.FillRect(new URect(x, 0, w, MessageRect.H));
            }
            c.SetForeground(MessageText);
            int count = charCount == 0xFFFF ? -1 : charCount;
            if (exPos >= 0 && exPos < charCount)
            {   // the matched part, then the rest in the completion's colour
                c.Text(3, baseY, TextAlign.Left, text, exPos);
                c.SetForeground(MessageExtraText);
                int x = 3;
                for (int i = 0; i < exPos; ++i)
                    x += deltas[i];
                c.Text(x, baseY, TextAlign.Left, SkipRunes(text, exPos));
            }
            else
                c.Text(3, baseY, TextAlign.Left, text, count);
        }
        if ((flags & SisMessageFlags.SetFlash) != 0)
            flash = MessageRect;
        c.SetClipRect(null);
        c.SetContext(old);
        return true;
    }

    // skipUTF8Chars: the text after its first n characters.
    private static string SkipRunes(string text, int n)
    {
        int at = 0;
        foreach (var r in text.EnumerateRunes())
        {
            if (n-- <= 0)
                break;
            at += r.Utf16SequenceLength;
        }
        return text[Math.Min(at, text.Length)..];
    }

    /// <summary>DrawStatusMessage with a text: the status area's message box cleared and the text centred in it.</summary>
    public static void Status(UqmCanvas c, string text) => StarbaseScreens.StatusMessage(c, text);

    /// <summary>DateToString: "MONTH DD·YYYY" (DrawStatusMessage (NULL)'s in flight, SMM_DATE).</summary>
    public static string Date(int month, int day, int year, Func<int, string> gameString) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{gameString(GameStrings.MonthsBase + month - 1)} {day:00}{CommText.MiddleDot}{year:0000}");
}

/// <summary>What DrawSISMessage (NULL) takes the place to be (LOBYTE (CurrentActivity) and inHyperSpace).</summary>
public enum SisPlace
{
    /// <summary>IN_ENCOUNTER and the rest: nothing.</summary>
    Other,
    /// <summary>IN_HYPERSPACE outside QuasiSpace.</summary>
    Hyperspace,
    /// <summary>IN_HYPERSPACE in QuasiSpace (ARILOU_SPACE_SIDE over 1).</summary>
    QuasiSpace,
    /// <summary>IN_INTERPLANETARY: the system's name.</summary>
    System,
    /// <summary>IN_LAST_BATTLE: the system's name.</summary>
    LastBattle,
}

/// <summary>
/// DrawAutoPilotMessage (sis.c:1528-1584): while the autopilot is set or
/// there's no fuel aboard, every 9/120 of a second (BLINK_RATE, ONE_SECOND
/// * 3 / 40: 63 of UQM's 840 ticks) "AUTO-PILOT" (or "OUT OF FUEL") drawn
/// in the message box in the next colour of <see cref="SisBoxes.AutopilotColors"/>
/// (the colour moving on even when it isn't drawn: a lost flagship or an
/// abort); when that ends, the place's own message drawn back, the colours
/// started again. Its statics are this object's: one a player.
/// </summary>
public sealed class AutopilotMessage
{
    /// <summary>BLINK_RATE, in UQM's ticks (ONE_SECOND 840).</summary>
    public const long BlinkRate = 840 * 3 / 40;

    private bool _lastPilot;
    private long _nextTime;
    private int _cycle;

    /// <summary>The colour the next blink draws in (cycle_index).</summary>
    public int Cycle => _cycle;

    /// <summary>DrawAutoPilotMessage (TRUE): just a reset (LastPilot cleared), nothing drawn.</summary>
    public void Reset() => _lastPilot = false;

    /// <summary>
    /// DrawAutoPilotMessage (FALSE) at <paramref name="now"/> (ticks):
    /// <paramref name="autopilot"/> whether one is set, <paramref name="outOfFuel"/>
    /// FuelOnBoard 0, <paramref name="canDraw"/> neither CHECK_ABORT nor the
    /// flagship lost (CrewEnlisted ~0), <paramref name="placeMessage"/>
    /// DrawSISMessage (NULL)'s words, <paramref name="gameString"/> the
    /// game's strings.
    /// </summary>
    public void Draw(UqmCanvas c, long now, bool autopilot, bool outOfFuel, bool canDraw, string placeMessage,
        Func<int, string> gameString)
    {
        bool onAutopilot = autopilot || outOfFuel;
        if (!onAutopilot && !_lastPilot)
            return;
        if (!onAutopilot)
        {   // the autopilot aborted: the message back
            SisBoxes.Message(c, placeMessage);
            _cycle = 0;
        }
        else if (now >= _nextTime)
        {
            if (canDraw)
            {
                var old = c.SetContext(c.OffScreen);
                c.SetForeground(SisBoxes.AutopilotColors[_cycle]);
                SisBoxes.Message(c, gameString(GameStrings.NavigationBase + (outOfFuel ? 2 : 3)), myColor: true);
                c.SetContext(old);
            }
            _cycle = (_cycle + 1) % SisBoxes.AutopilotColors.Length;
            _nextTime = now + BlinkRate;
        }
        _lastPilot = onAutopilot;
    }
}
