// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using Crateris.Core.Story;
using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>
/// The hypnotised player's screen during their ship's journey to the
/// Ur-Quan (the owner's decision of 2026-11-29, stage 3c item 10; not
/// UQM's, whose screen stays black for the days): the captain's log
/// (<see cref="CaptainsLog"/>) on black, its entries one below another as
/// they come, each wrapped to the screen in the player's font (UQM's
/// player.fon, the captain's own replies'), the last, the Ur-Quan calling,
/// faint. Laid out in UQM's pixels on its 320 x 240 screen. No UQM font
/// has the scrambled date's ▒ (U+2592): a character the font lacks is drawn
/// as <see cref="Garbled"/> ('#', the closest it has to a shaded block).
/// </summary>
public static class CaptainsLogScreen
{
    /// <summary>UQM's screen, in its pixels.</summary>
    public const int Width = 320, Height = 240;

    /// <summary>The font (FONTRES "font.player": PlayerFont, the communication screen's replies').</summary>
    public const string Font = "player";

    /// <summary>The margins: left and right, and above the first entry.</summary>
    public const int Margin = 16, Top = 32;

    /// <summary>What a character the font hasn't got is drawn as (the scrambled date's ▒ in every UQM font).</summary>
    public const char Garbled = '#';

    /// <summary>The entries' colour (COMM_PLAYER_TEXT_HIGHLIGHT_COLOR) and the faint one's.</summary>
    public static readonly Rgb Text = new(0xD6, 0xD6, 0xD6), Faint = new(0x52, 0x52, 0x52);

    /// <summary>The text as the font can draw it: every character it lacks drawn as <see cref="Garbled"/> (or '?' without that either).</summary>
    public static string Drawable(UqmFont font, string text)
    {
        char garbled = font.Glyph(Garbled) is null ? '?' : Garbled;
        var s = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
            s.Append(rune.Value == ' ' || font.Glyph(rune.Value) is not null ? rune.ToString() : garbled.ToString());
        return s.ToString();
    }

    /// <summary>A text wrapped word by word to a width in the font (a word too wide alone has a line of its own).</summary>
    public static List<string> Wrap(UqmFont font, string text, int width)
    {
        var lines = new List<string>();
        string line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string longer = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && font.Width(longer) > width)
            {
                lines.Add(line);
                line = word;
            }
            else
                line = longer;
        }
        if (line.Length > 0)
            lines.Add(line);
        return lines;
    }

    /// <summary>
    /// The screen with the first <paramref name="entries"/> entries shown:
    /// each entry's lines from the top, a blank line between entries, the
    /// faint one in its colour. Nothing for none (the screen black).
    /// </summary>
    public static List<DrawnText> Layout(UqmFont font, int entries)
    {
        var drawn = new List<DrawnText>();
        int y = Top;
        foreach (var entry in CaptainsLog.Entries.Take(Math.Clamp(entries, 0, CaptainsLog.Entries.Count)))
        {
            foreach (var line in Wrap(font, Drawable(font, entry.Text), Width - 2 * Margin))
            {
                drawn.Add(new DrawnText(font, font.Layout(line, Margin, y), entry.Faint ? Faint : Text));
                y += font.Leading;
            }
            y += font.Leading;
        }
        return drawn;
    }
}
