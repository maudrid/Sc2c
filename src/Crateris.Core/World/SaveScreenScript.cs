// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Globalization;

namespace Crateris.Core.World;

/// <summary>
/// The save/load screen's testing entry (stage 6a item 2):
/// --save-screen MODE[:FRAME] opens the host's Save or Load screen (MODE
/// save or load) at that frame of the game (48 if not given), and
/// --save-screen-keys KEYS gives keys to the screen up, however it was
/// opened (by --save-screen, or by the game menu since item 3, a --script
/// driving the menu), one a frame from the frame after it opens, through
/// each screen opened in turn: up, down, left, right, pageup, pagedown,
/// select, cancel (the menu's cancel alone), escape (Escape: it leaves the
/// list and gives up a naming), home, end, delete, backspace, and
/// type:TEXT (TEXT's characters typed, one a frame), separated by commas.
/// <see cref="Saving"/> is null with no --save-screen (the keys alone).
/// </summary>
public sealed record SaveScreenScript(bool? Saving, long Frame, IReadOnlyList<(SaveKey? Key, string? Typed)> Steps)
{
    /// <summary>The frame the screen opens at when none is given.</summary>
    public const long DefaultFrame = 48;

    /// <summary>
    /// --save-screen's MODE[:FRAME] (null: none, the keys for the screens
    /// the game menu opens) and --save-screen-keys' KEYS (null: none); an
    /// <see cref="ArgumentException"/> if they aren't.
    /// </summary>
    public static SaveScreenScript Parse(string? mode, string? keys)
    {
        var parts = (mode ?? "").Split(':');
        bool? saving = mode is null ? null : parts[0] switch
        {
            "save" => true,
            "load" => false,
            _ => throw new ArgumentException($"--save-screen is save or load, then :FRAME if given, not \"{mode}\""),
        };
        long frame = DefaultFrame;
        if (mode is not null && parts.Length > 2 || (mode is not null && parts.Length == 2
                && (!long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out frame) || frame < 1)))
            throw new ArgumentException($"--save-screen's FRAME is a number of frames from 1, not \"{mode}\"");
        var steps = new List<(SaveKey?, string?)>();
        foreach (var part in (keys ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.StartsWith("type:", StringComparison.Ordinal))
            {
                if (part.Length == 5)
                    throw new ArgumentException("--save-screen-keys' type: has no text");
                foreach (var rune in part[5..].EnumerateRunes())
                    steps.Add((null, rune.ToString()));
                continue;
            }
            SaveKey key = part.Trim() switch
            {
                "up" => SaveKey.Up,
                "down" => SaveKey.Down,
                "left" => SaveKey.Left,
                "right" => SaveKey.Right,
                "pageup" => SaveKey.PageUp,
                "pagedown" => SaveKey.PageDown,
                "select" => SaveKey.Select,
                "cancel" => SaveKey.Cancel,
                "escape" => SaveKey.Escape,
                "home" => SaveKey.Home,
                "end" => SaveKey.End,
                "delete" => SaveKey.Delete,
                "backspace" => SaveKey.Backspace,
                _ => throw new ArgumentException($"--save-screen-keys has no key \"{part}\" (up, down, left, right, pageup, pagedown, "
                                                 + "select, cancel, escape, home, end, delete, backspace, type:TEXT)"),
            };
            steps.Add((key, null));
        }
        return new SaveScreenScript(saving, frame, steps);
    }
}
