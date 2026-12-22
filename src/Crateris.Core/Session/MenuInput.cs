// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/gameinp.c UpdateInputState,
// _check_for_pulse, _check_gestalt, SetMenuRepeatDelay, ResetKeyRepeat,
// PulsedInputToBattleInput, FlushInput and DoInput's menu sounds; libs/input/sdl/input.c and
// vcontrol.c: the keys' counters and their frame-start bit, the character
// buffer, character mode, TFB_ResetControls; content/menu.key's keyboard
// bindings), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
// 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using Crateris.Core.Combat;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>
/// UQM's menu keys (controls.h, KEY_MENU_UP to KEY_MENU_NEXT), as flags. The
/// pause, exit, abort, debug and fullscreen keys aren't here: the game's own
/// keys take them. The flight templates' keys are the sides'
/// (<see cref="MenuInput.BattleKeyDown"/>).
/// </summary>
[Flags]
public enum MenuKeys
{
    None = 0,
    Up = 1 << 0,
    Down = 1 << 1,
    Left = 1 << 2,
    Right = 1 << 3,
    Select = 1 << 4,
    Cancel = 1 << 5,
    Special = 1 << 6,
    PageUp = 1 << 7,
    PageDown = 1 << 8,
    Home = 1 << 9,
    End = 1 << 10,
    ZoomIn = 1 << 11,
    ZoomOut = 1 << 12,
    Delete = 1 << 13,
    Backspace = 1 << 14,
    EditCancel = 1 << 15,
    Search = 1 << 16,
    Next = 1 << 17,
}

/// <summary>The menu sounds (sounds.h's MENU_SOUND_EFFECT): what a menu screen plays (stage 6c item 7 sounds them: <see cref="MenuPair"/>).</summary>
public enum MenuSound { Move, Success, Failure, Invoked }

/// <summary>
/// UQM's default keyboard bindings of the menu keys (content/menu.key), by
/// UQM's key names (libs/input/sdl/keynames.c: "Up", "PageUp", "Return",
/// "Escape", "Space", "/", "F6", "Keypad-+"...). A key can be bound to
/// several menu keys (PageUp is both page up and zoom in, Escape both
/// cancel and the text entry's cancel).
/// </summary>
public static class MenuKeyBindings
{
    private static readonly Dictionary<string, MenuKeys> Keys = new(StringComparer.Ordinal)
    {
        ["Up"] = MenuKeys.Up, ["Down"] = MenuKeys.Down, ["Right"] = MenuKeys.Right, ["Left"] = MenuKeys.Left,
        ["PageUp"] = MenuKeys.PageUp | MenuKeys.ZoomIn, ["PageDown"] = MenuKeys.PageDown | MenuKeys.ZoomOut,
        ["Home"] = MenuKeys.Home, ["End"] = MenuKeys.End,
        ["Return"] = MenuKeys.Select, ["RightControl"] = MenuKeys.Select, ["Keypad-Enter"] = MenuKeys.Select,
        ["Space"] = MenuKeys.Cancel, ["RightShift"] = MenuKeys.Cancel, ["Escape"] = MenuKeys.Cancel | MenuKeys.EditCancel,
        ["Keypad-0"] = MenuKeys.Cancel,
        ["Keypad-8"] = MenuKeys.Up, ["Keypad-2"] = MenuKeys.Down, ["Keypad-4"] = MenuKeys.Left, ["Keypad-6"] = MenuKeys.Right,
        ["Keypad-9"] = MenuKeys.PageUp, ["Keypad-3"] = MenuKeys.PageDown, ["Keypad-7"] = MenuKeys.Home, ["Keypad-1"] = MenuKeys.End,
        ["Keypad-+"] = MenuKeys.ZoomIn, ["Keypad--"] = MenuKeys.ZoomOut,
        ["Delete"] = MenuKeys.Delete, ["Keypad-."] = MenuKeys.Delete, ["Backspace"] = MenuKeys.Backspace,
        ["/"] = MenuKeys.Search, ["F6"] = MenuKeys.Search, ["Tab"] = MenuKeys.Next,
        ["LeftAlt"] = MenuKeys.Special, ["RightAlt"] = MenuKeys.Special,
    };

    /// <summary>How many keys menu.key binds to menu keys.</summary>
    public static int Count => Keys.Count;

    /// <summary>The menu keys a keyboard key is bound to (none for a key menu.key doesn't bind).</summary>
    public static MenuKeys Of(string uqmKeyName) => Keys.GetValueOrDefault(uqmKeyName);
}

/// <summary>
/// UQM's menu input (gameinp.c over libs/input/sdl): keys go down and up
/// between frames (<see cref="KeyDown"/>, <see cref="KeyUp"/>, each a
/// counter with a frame-start bit, so a key pressed and let go within a
/// frame still counts for that frame), the text typed goes to a character
/// buffer (<see cref="Type"/>), and each frame <see cref="Update"/> works
/// out which keys pulse, by the screen's repeat: a key held repeats after
/// the longest delay, each repeat sooner by the step down to the shortest;
/// in gestalt mode all the keys share one repeat (the star map's). As UQM
/// 0.8.0's default SDL2 build: a key's own repeats aren't key presses (the
/// view sends only the first), and the characters come as typed, the
/// system's repeat included (SDL2's text input; the SDL1 build's own repeat
/// of the last character, KEY_MENU_ANY, isn't modelled). Times are UQM's
/// ticks (<see cref="OneSecond"/> a second). The flight templates' keys pulse
/// as the menu's do: here a side's battle keys (<see cref="BattleKeyDown"/>,
/// <see cref="BattlePulsed"/>), which Super Melee's picks go by (stage 6d
/// item 5).
/// </summary>
public sealed class MenuInput
{
    /// <summary>ONE_SECOND (libs/timelib.h): UQM's ticks a second.</summary>
    public const int OneSecond = 840;

    /// <summary>KBDBUFSIZE (input.c): the character buffer holds one less.</summary>
    private const int CharBufferSize = 1 << 8;

    // vcontrol.h's VCONTROL_STARTBIT and VCONTROL_MASK.
    private const int StartBit = 0x10000, CountMask = 0x0FFFF;

    // The menu's keys, then each side's battle keys (BattleInput's bits), all in one array as they pulse by the same rules.
    private const int MenuKeyCount = 18, BattleKeyCount = 7, Sides = 2, KeyCount = MenuKeyCount + Sides * BattleKeyCount;

    // ImmediateInputState (the keys' counters), CachedInputState, OldInputState, PulsedInputState.
    private readonly int[] _immediate = new int[KeyCount];
    private readonly int[] _cached = new int[KeyCount];
    private readonly int[] _old = new int[KeyCount];
    private readonly int[] _pulsed = new int[KeyCount];
    // RepeatDelays and Times.
    private readonly long[] _delays = new long[KeyCount];
    private readonly long[] _times = new long[KeyCount];
    private long _gestaltDelay, _gestaltTime;
    private bool _oldGestalt, _cachedGestalt;
    private long _minAccel, _maxAccel, _stepAccel;
    private bool _gestaltKeys;
    private readonly Queue<char> _chars = new();
    private MenuPair _sounds;

    /// <summary>A key bound to <paramref name="bound"/> goes down (a first press, not the system's repeat).</summary>
    public void KeyDown(MenuKeys bound)
    {
        for (int i = 0; i < MenuKeyCount; ++i)
        {
            if (((int)bound & (1 << i)) != 0)
                Press(i);
        }
    }

    private void Press(int i) => _immediate[i] = (_immediate[i] + 1) | StartBit;

    private void Release(int i)
    {
        int v = _immediate[i] & CountMask;
        if (v > 0)
            _immediate[i] = (v - 1) | (_immediate[i] & StartBit);
    }

    /// <summary>A key bound to <paramref name="bound"/> comes up (a key the last flush caught held counts nothing).</summary>
    public void KeyUp(MenuKeys bound)
    {
        for (int i = 0; i < MenuKeyCount; ++i)
        {
            if (((int)bound & (1 << i)) != 0)
                Release(i);
        }
    }

    /// <summary>A key bound to a side's battle keys (ImmediateInputState.key, by the side's template) goes down: as <see cref="KeyDown"/>.</summary>
    public void BattleKeyDown(int side, BattleInput bound)
    {
        for (int i = 0; i < BattleKeyCount; ++i)
        {
            if (((int)bound & (1 << i)) != 0)
                Press(BattleKey(side, i));
        }
    }

    /// <summary>A key bound to a side's battle keys comes up: as <see cref="KeyUp"/>.</summary>
    public void BattleKeyUp(int side, BattleInput bound)
    {
        for (int i = 0; i < BattleKeyCount; ++i)
        {
            if (((int)bound & (1 << i)) != 0)
                Release(BattleKey(side, i));
        }
    }

    private static int BattleKey(int side, int bit) =>
        side is 0 or 1 ? MenuKeyCount + side * BattleKeyCount + bit : throw new ArgumentOutOfRangeException(nameof(side), side, "a side is 0 or 1");

    /// <summary>PulsedInputToBattleInput: a side's battle keys that act this frame.</summary>
    public BattleInput BattlePulsed(int side) => BattleFlags(_pulsed, side);

    /// <summary>CurrentInputToBattleInput: a side's battle keys held this frame, or pressed and let go since the last: what its ship flies by.</summary>
    public BattleInput BattleCurrent(int side) => BattleFlags(_cached, side);

    private static BattleInput BattleFlags(int[] state, int side)
    {
        var keys = BattleInput.None;
        for (int i = 0; i < BattleKeyCount; ++i)
        {
            if (state[BattleKey(side, i)] != 0)
                keys |= (BattleInput)(1 << i);
        }
        return keys;
    }

    /// <summary>
    /// Text typed (SDL2's text input): each character to the buffer while
    /// there's room, one outside the 16-bit range as U+FFFD; a NUL ends it.
    /// </summary>
    public void Type(string text)
    {
        foreach (var r in text.EnumerateRunes())
        {
            if (r.Value == 0)
                return;
            if (_chars.Count < CharBufferSize - 1)
                _chars.Enqueue(r.Value > 0xFFFF ? '\uFFFD' : (char)r.Value);
        }
    }

    /// <summary>GetNextCharacter: the next character typed, or null.</summary>
    public char? NextCharacter() => _chars.Count > 0 ? _chars.Dequeue() : null;

    private static readonly (MenuKeys Menu, TextKeys Text)[] TextKeyMap =
    {
        (MenuKeys.Up, TextKeys.Up), (MenuKeys.Down, TextKeys.Down), (MenuKeys.Left, TextKeys.Left),
        (MenuKeys.Right, TextKeys.Right), (MenuKeys.PageUp, TextKeys.PageUp), (MenuKeys.PageDown, TextKeys.PageDown),
        (MenuKeys.Home, TextKeys.Home), (MenuKeys.End, TextKeys.End), (MenuKeys.Delete, TextKeys.Delete),
        (MenuKeys.Backspace, TextKeys.Backspace), (MenuKeys.Select, TextKeys.Select), (MenuKeys.EditCancel, TextKeys.Cancel),
    };

    /// <summary>
    /// A frame of a text entry (DoTextEntry), after <see cref="Update"/>:
    /// the characters typed since the last, and the keys pulsing now. Its
    /// <see cref="TextEntry.Refusals"/> are failure sounds to play.
    /// </summary>
    public TextEntryStep StepText(TextEntry entry)
    {
        var typed = new StringBuilder();
        while (NextCharacter() is char c)
            typed.Append(c);
        var keys = TextKeys.None;
        var pulsed = Pulsed;
        foreach (var (menu, text) in TextKeyMap)
        {
            if ((pulsed & menu) != 0)
                keys |= text;
        }
        return entry.Step(typed.ToString(), keys);
    }

    /// <summary>The keys held or pressed since the last frame (ImmediateInputState).</summary>
    public MenuKeys Held => Flags(_immediate);

    /// <summary>
    /// CurrentInputState after <see cref="Update"/>: the keys held this
    /// frame, or pressed and let go since the last (AnyButtonPress's
    /// answer: any of them; the spheres' walk, stage 6b item 7).
    /// </summary>
    public MenuKeys Current => Flags(_cached);

    /// <summary>AnyButtonPress's answer after <see cref="Update"/>: any key held this frame, the menus' or a side's.</summary>
    public bool AnyCurrent => _cached.Any(v => v != 0);

    /// <summary>PulsedInputState: the keys that act this frame.</summary>
    public MenuKeys Pulsed => Flags(_pulsed);

    public bool IsPulsed(MenuKeys key) => (Pulsed & key) != 0;

    private static MenuKeys Flags(int[] state)
    {
        var keys = MenuKeys.None;
        for (int i = 0; i < MenuKeyCount; ++i)
        {
            if (state[i] != 0)
                keys |= (MenuKeys)(1 << i);
        }
        return keys;
    }

    /// <summary>
    /// UpdateInputState at <paramref name="now"/>: the keys as they stand
    /// (their frame-start bits then cleared, BeginInputFrame), then which
    /// pulse by the repeat.
    /// </summary>
    public void Update(long now)
    {
        for (int i = 0; i < KeyCount; ++i)
        {
            _old[i] = _cached[i];
            _cached[i] = _immediate[i];
            _immediate[i] &= CountMask;
        }
        if (_gestaltKeys)
            CheckGestalt(now);
        else
        {
            for (int i = 0; i < KeyCount; ++i)
                CheckForPulse(i, now);
        }
    }

    private void CheckForPulse(int i, long now)
    {
        if (_cached[i] != 0 && _old[i] != 0)
        {
            if (now - _times[i] < _delays[i])
                _pulsed[i] = 0;
            else
            {
                _pulsed[i] = _cached[i];
                if (_delays[i] > _minAccel)
                    _delays[i] -= _stepAccel;
                if (_delays[i] < _minAccel)
                    _delays[i] = _minAccel;
                _times[i] = now;
            }
        }
        else
        {
            _pulsed[i] = _cached[i];
            _times[i] = now;
            _delays[i] = _maxAccel;
        }
    }

    private void CheckGestalt(long now)
    {
        _oldGestalt = _cachedGestalt;
        // Read after the frame-start bits are cleared, as UQM reads it: a
        // key pressed and let go within the frame doesn't hold the gestalt.
        _cachedGestalt = false;
        for (int i = 0; i < KeyCount; ++i)
            _cachedGestalt |= _immediate[i] != 0;
        if (_oldGestalt && _cachedGestalt)
        {
            if (now - _gestaltTime < _gestaltDelay)
                Array.Clear(_pulsed);
            else
            {
                Array.Copy(_cached, _pulsed, KeyCount);
                if (_gestaltDelay > _minAccel)
                    _gestaltDelay -= _stepAccel;
                if (_gestaltDelay < _minAccel)
                    _gestaltDelay = _minAccel;
                _gestaltTime = now;
            }
        }
        else
        {
            Array.Copy(_cached, _pulsed, KeyCount);
            _gestaltTime = now;
            _gestaltDelay = _maxAccel;
        }
    }

    /// <summary>SetMenuRepeatDelay: the repeat's shortest, longest and step (ticks), gestalt or not; every key's repeat starts over at <paramref name="now"/>.</summary>
    public void SetRepeat(long min, long max, long step, bool gestalt, long now)
    {
        _minAccel = min;
        _maxAccel = max;
        _stepAccel = step;
        _gestaltKeys = gestalt;
        ResetKeyRepeat(now);
    }

    /// <summary>SetDefaultMenuRepeatDelay: half a second, then a twelfth of a second sooner each time, each key its own.</summary>
    public void SetDefaultRepeat(long now) => SetRepeat(OneSecond / 12, OneSecond / 2, OneSecond / 12, false, now);

    private void ResetKeyRepeat(long now)
    {
        Array.Fill(_delays, _maxAccel);
        Array.Fill(_times, now);
        _gestaltDelay = _maxAccel;
        _gestaltTime = now;
    }

    /// <summary>
    /// FlushInput: every key's counter zeroed (a key held now counts again
    /// only once pressed again), the characters dropped, nothing pulsing.
    /// </summary>
    public void Flush()
    {
        ResetControls();
        _chars.Clear();
        Array.Clear(_pulsed);
        Array.Clear(_cached);
        _cachedGestalt = false;
    }

    // VControl_ResetInput.
    private void ResetControls() => Array.Clear(_immediate);

    /// <summary>EnterCharacterMode: the characters dropped, the keys' counters zeroed.</summary>
    public void EnterCharacterMode()
    {
        _chars.Clear();
        ResetControls();
    }

    /// <summary>ExitCharacterMode: the keys' counters zeroed, the characters dropped.</summary>
    public void ExitCharacterMode()
    {
        ResetControls();
        _chars.Clear();
    }

    /// <summary>SetMenuSounds: the keys that sound "move" (<paramref name="move"/>) and "success" (<paramref name="success"/>) as they pulse.</summary>
    public void SetMenuSounds(MenuKeys move, MenuKeys success)
    {
        _sounds = new MenuPair(move, success);
    }

    /// <summary>SetMenuSounds with one of the screens' pairs.</summary>
    public void SetMenuSounds(MenuPair pair) => _sounds = pair;

    /// <summary>DoInput's sound for the frame's pulsing keys (after <see cref="Update"/>), by the pair set (<see cref="MenuPair.Of(MenuKeys)"/>).</summary>
    public MenuSound? FrameSound() => _sounds.Of(Pulsed);
}
