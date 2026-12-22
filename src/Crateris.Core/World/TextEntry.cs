// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/getchar.c DoTextEntry and
// its joystick alphabet; libs/strings/unicode.c UniChar_isPrint),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and
// the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;

namespace Crateris.Core.World;

/// <summary>The keys a text entry takes (UQM's KEY_MENU_* in DoTextEntry), beside the characters typed.</summary>
public enum TextKey
{
    /// <summary>The joystick alphabet: the character at the cursor one back (or a new one).</summary>
    Up,
    /// <summary>The joystick alphabet: the character at the cursor one on (or a new one).</summary>
    Down,
    Left,
    Right,
    /// <summary>The joystick alphabet: the character at the cursor's case changed, or the case of new ones.</summary>
    PageUp,
    /// <summary>As <see cref="PageUp"/>.</summary>
    PageDown,
    Home,
    End,
    Delete,
    Backspace,
    /// <summary>KEY_MENU_SELECT: the text is done.</summary>
    Select,
    /// <summary>KEY_MENU_EDIT_CANCEL (Escape): the entry is given up.</summary>
    Cancel,
}

/// <summary>The keys a frame of a text entry takes, as flags: several can pulse in one frame (<see cref="TextEntry.Step(string?, TextKeys)"/>).</summary>
[Flags]
public enum TextKeys
{
    None = 0,
    Up = 1 << (int)TextKey.Up,
    Down = 1 << (int)TextKey.Down,
    Left = 1 << (int)TextKey.Left,
    Right = 1 << (int)TextKey.Right,
    PageUp = 1 << (int)TextKey.PageUp,
    PageDown = 1 << (int)TextKey.PageDown,
    Home = 1 << (int)TextKey.Home,
    End = 1 << (int)TextKey.End,
    Delete = 1 << (int)TextKey.Delete,
    Backspace = 1 << (int)TextKey.Backspace,
    Select = 1 << (int)TextKey.Select,
    Cancel = 1 << (int)TextKey.Cancel,
}

/// <summary>What a frame of a text entry did (flags).</summary>
[Flags]
public enum TextEntryStep
{
    None = 0,
    /// <summary>The text or the cursor changed (and the change was taken).</summary>
    Changed = 1,
    /// <summary>
    /// MENU_SOUND_FAILURE: a character that doesn't fit, or a change refused
    /// (and undone); UQM plays one for each (<see cref="TextEntry.Refusals"/>).
    /// </summary>
    Refused = 2,
    /// <summary>Select: the entry is over, the text taken.</summary>
    Done = 4,
    /// <summary>Escape: the entry is over, given up.</summary>
    Cancelled = 8,
}

/// <summary>
/// The joystick alphabet (the text.joyalpha string table): the characters
/// Up and Down step through, and the case pairs PageUp and PageDown switch
/// between (the upper-case register's and the lower-case's, as long as the
/// shorter of the two).
/// </summary>
public sealed class JoystickAlphabet
{
    public JoystickAlphabet(string alpha, string upper, string lower)
    {
        Alpha = alpha.EnumerateRunes().ToArray();
        Upper = upper.EnumerateRunes().ToArray();
        Lower = lower.EnumerateRunes().ToArray();
        RegisterLength = Math.Min(Upper.Count, Lower.Count);
    }

    public IReadOnlyList<Rune> Alpha { get; }
    public IReadOnlyList<Rune> Upper { get; }
    public IReadOnlyList<Rune> Lower { get; }

    /// <summary>JoyRegLength: the case pairs, the shorter register's length.</summary>
    public int RegisterLength { get; }

    /// <summary>The alphabet in the string table's first three strings (none: no joystick alphabet).</summary>
    public static JoystickAlphabet? Of(IReadOnlyList<string> table) =>
        table.Count >= 3 && table[0].Length > 0 ? new JoystickAlphabet(table[0], table[1], table[2]) : null;

    internal int Find(Rune ch, IReadOnlyList<Rune> set, int size)
    {
        for (int i = 0; i < size && i < set.Count; ++i)
            if (set[i] == ch)
                return i;
        return -1;
    }

    internal bool IsLower(Rune ch) => Find(ch, Lower, RegisterLength) >= 0;

    internal Rune ToUpper(Rune ch) => Switch(ch, Lower, Upper);

    internal Rune ToLower(Rune ch) => Switch(ch, Upper, Lower);

    private Rune Switch(Rune ch, IReadOnlyList<Rune> from, IReadOnlyList<Rune> to)
    {
        int i = Find(ch, from, RegisterLength);
        return i >= 0 ? to[i] : ch;
    }
}

/// <summary>
/// A line of text typed in place, as UQM's DoTextEntry takes it (getchar.c):
/// characters typed go in at the cursor while the text's UTF-8 bytes stay
/// under <see cref="MaxSize"/> (its buffer, with the terminating NUL);
/// Delete, Backspace, Left, Right, Home and End edit and move as usual; Up,
/// Down, PageUp and PageDown work the joystick alphabet at the cursor; a
/// frame's changes go to <see cref="Changed"/>, which can refuse them (they're
/// undone: the save/load screen's name that would be wider than its box);
/// Select ends it, Escape gives it up. The cursor counts characters.
/// </summary>
public sealed class TextEntry
{
    private List<Rune> _text;

    /// <param name="text">The text to start from.</param>
    /// <param name="maxSize">tes.MaxSize: the buffer's bytes; the text stays under it.</param>
    /// <param name="joystick">The joystick alphabet (none: Up, Down, PageUp and PageDown do nothing).</param>
    /// <param name="cursor">tes.CursorPos: where the cursor starts, in characters (none: at the text's end).</param>
    public TextEntry(string text, int maxSize, JoystickAlphabet? joystick, int? cursor = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (maxSize < 1)
            throw new ArgumentOutOfRangeException(nameof(maxSize), maxSize, "at least the NUL");
        MaxSize = maxSize;
        Joystick = joystick;
        _text = text.EnumerateRunes().ToList();
        if (Bytes(_text) >= maxSize)
            throw new ArgumentException($"\"{text}\" doesn't fit {maxSize} bytes with its NUL", nameof(text));
        if (cursor is int at && (at < 0 || at > _text.Count))
            throw new ArgumentOutOfRangeException(nameof(cursor), at, "in the text, or at its end");
        Cursor = cursor ?? _text.Count;
    }

    public int MaxSize { get; }

    public JoystickAlphabet? Joystick { get; }

    /// <summary>The text as it stands.</summary>
    public string Text => string.Concat(_text.Select(r => r.ToString()));

    /// <summary>The text's characters.</summary>
    public int Length => _text.Count;

    /// <summary>The text's UTF-8 bytes.</summary>
    public int ByteCount => Bytes(_text);

    /// <summary>CursorPos: the characters before the cursor.</summary>
    public int Cursor { get; private set; }

    /// <summary>JoystickMode: the last change was the joystick alphabet's (the cursor drawn as a block), not a character typed.</summary>
    public bool JoystickMode { get; private set; }

    /// <summary>UpperRegister: the case new characters from the joystick alphabet take.</summary>
    public bool UpperRegister { get; private set; } = true;

    /// <summary>
    /// The failure sounds (MENU_SOUND_FAILURE) the last <see cref="Step(string?, TextKeys)"/>
    /// played, as DoTextEntry plays them: one for each typed character that
    /// doesn't fit, one for a joystick character that doesn't fit, one for
    /// the frame's changes refused.
    /// </summary>
    public int Refusals { get; private set; }

    /// <summary>The change callback: false refuses a frame's changes (undone, MENU_SOUND_FAILURE).</summary>
    public Func<TextEntry, bool>? Changed { get; set; }

    private static int Bytes(IEnumerable<Rune> text) => text.Sum(r => r.Utf8SequenceLength);

    /// <summary>
    /// UniChar_isPrint: a space, printable ASCII, or any character above
    /// U+00A0 outside the private use area.
    /// </summary>
    public static bool IsPrint(Rune ch) =>
        ch.Value == 0x20 || (ch.Value > 0xA0 && (ch.Value < 0xE000 || ch.Value > 0xF8FF)) || (ch.Value > 0x20 && ch.Value < 0x7F);

    /// <summary>
    /// One frame of input: the characters typed (in order), then the key
    /// (null for none), as DoTextEntry takes a frame's.
    /// </summary>
    public TextEntryStep Step(string? typed, TextKey? key) =>
        Step(typed, key is TextKey k ? (TextKeys)(1 << (int)k) : TextKeys.None);

    /// <summary>
    /// One frame of input as DoTextEntry takes it: the characters typed (in
    /// order), then the keys pulsing this frame: the first of Delete,
    /// Backspace, Left, Right, Home and End; the joystick alphabet's Up (or
    /// else Down) with PageUp or PageDown changing the case; then Select
    /// ends the entry, or else Cancel gives it up, or the frame's changes go
    /// to <see cref="Changed"/>.
    /// </summary>
    public TextEntryStep Step(string? typed, TextKeys keys)
    {
        var step = TextEntryStep.None;
        Refusals = 0;
        var cache = _text.ToList();
        int cacheCursor = Cursor;
        bool changed = false;
        // DoTextEntry's len, the bytes from the cursor on, goes stale with
        // Left: it doesn't grow by the character moved over (getchar.c's
        // "len += (prev - pStr)" adds nothing, pStr already being prev), so
        // for the rest of the frame the joystick alphabet sees the text as one
        // character short, ending before its last character (at the cursor,
        // when Left moved over the last one).
        bool leftMoved = false;
        foreach (var ch in (typed ?? "").EnumerateRunes())
        {
            JoystickMode = false;
            if (!IsPrint(ch))
                continue;
            if (ByteCount + ch.Utf8SequenceLength < MaxSize)
            {   // insert the character, when it fits
                _text.Insert(Cursor, ch);
                ++Cursor;
                changed = true;
            }
            else
                Refuse(ref step);
        }
        if ((keys & TextKeys.Delete) != 0)
        {
            if (Cursor < _text.Count)
            {
                _text.RemoveAt(Cursor);
                changed = true;
            }
        }
        else if ((keys & TextKeys.Backspace) != 0)
        {
            if (Cursor > 0)
            {
                _text.RemoveAt(--Cursor);
                changed = true;
            }
        }
        else if ((keys & TextKeys.Left) != 0)
        {
            if (Cursor > 0)
            {
                --Cursor;
                changed = true;
                leftMoved = true;
            }
        }
        else if ((keys & TextKeys.Right) != 0)
        {
            if (Cursor < _text.Count)
            {
                ++Cursor;
                changed = true;
            }
        }
        else if ((keys & TextKeys.Home) != 0)
        {
            if (Cursor > 0)
            {
                Cursor = 0;
                changed = true;
            }
        }
        else if ((keys & TextKeys.End) != 0)
        {
            if (Cursor < _text.Count)
            {
                Cursor = _text.Count;
                changed = true;
            }
        }
        const TextKeys joystickKeys = TextKeys.Up | TextKeys.Down | TextKeys.PageUp | TextKeys.PageDown;
        if (Joystick is { } joy && (keys & joystickKeys) != 0)
        {
            JoystickMode = true;
            // UQM's "if (len)": a character after the cursor, as the stale len has it.
            bool atChar = Cursor < _text.Count - (leftMoved ? 1 : 0);
            Rune ch;
            bool upper;
            if (atChar)
            {   // changing an existing character
                ch = _text[Cursor];
                upper = !joy.IsLower(ch);
            }
            else
            {   // adding a new one, its case the register's
                ch = joy.Alpha[0];
                upper = UpperRegister;
            }
            var newCh = ch;
            int i = joy.Find(joy.ToUpper(ch), joy.Alpha, joy.Alpha.Count);
            if ((keys & TextKeys.Up) != 0)
            {
                if (--i < 0)
                    i = joy.Alpha.Count - 1;
                newCh = joy.Alpha[i];
            }
            else if ((keys & TextKeys.Down) != 0)
            {
                if (++i >= joy.Alpha.Count)
                    i = 0;
                newCh = joy.Alpha[i];
            }
            if ((keys & (TextKeys.PageUp | TextKeys.PageDown)) != 0)
            {
                if (atChar)
                    newCh = upper ? joy.ToLower(newCh) : joy.ToUpper(newCh);
                else
                    UpperRegister = !UpperRegister;
            }
            else
                newCh = upper ? joy.ToUpper(newCh) : joy.ToLower(newCh);
            if (newCh != ch)
            {
                if (atChar)
                {   // the character changed in place, if the new one fits (after
                    // Left, UQM's stale len moves the wrong bytes when the new
                    // character's UTF-8 length isn't the old's: differences.md)
                    if (ByteCount - ch.Utf8SequenceLength + newCh.Utf8SequenceLength < MaxSize)
                    {
                        _text[Cursor] = newCh;
                        changed = true;
                    }
                }
                else if (Bytes(_text.Take(Cursor)) + newCh.Utf8SequenceLength < MaxSize)
                {   // put at the cursor, which stays where it is, the text ended
                    // after it (UQM's "append": after Left, the character moved
                    // over, the text's last, is overwritten)
                    _text.RemoveRange(Cursor, _text.Count - Cursor);
                    _text.Add(newCh);
                    changed = true;
                }
                else
                    Refuse(ref step);
            }
        }
        if ((keys & TextKeys.Select) != 0)
            return step | (changed ? TextEntryStep.Changed : 0) | TextEntryStep.Done;
        if ((keys & TextKeys.Cancel) != 0)
            return step | (changed ? TextEntryStep.Changed : 0) | TextEntryStep.Cancelled;
        if (changed)
        {
            if (Changed is { } accept && !accept(this))
            {   // the change refused: undone
                _text = cache;
                Cursor = cacheCursor;
                Refuse(ref step);
                return step;
            }
            step |= TextEntryStep.Changed;
        }
        return step;
    }

    private void Refuse(ref TextEntryStep step)
    {
        step |= TextEntryStep.Refused;
        ++Refusals;
    }
}
