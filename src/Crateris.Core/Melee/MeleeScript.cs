// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/melee.c,
// pickmele.c, src/uqm/build.c), Copyright the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
using System.Globalization;
using Crateris.Core.Combat;
using Crateris.Core.Session;

namespace Crateris.Core.Melee;

/// <summary>
/// The testing option --melee-script: the keys of a melee, played a frame at
/// a time (<see cref="Next"/>, before each <see cref="MeleeSession.Advance"/>);
/// --melee-script2 another beside it, whose ship's keys are the second player's
/// at the same keyboard (stage 6d item 9).
/// Steps by commas:
/// <list type="bullet">
/// <item>keys, joined by +: a tap (down for a frame, up for one), or with :N
/// held for N frames, one that the next step holds too staying down. The
/// menu's: up, down, menuleft, menuright, select, cancel, delete, pageup,
/// pagedown, home, end, backspace. The ship's, and the picks': left, right,
/// thrust, back, fire, special, escape.</item>
/// <item>none:N: nothing for N frames.</item>
/// <item>until:STATE: nothing until the melee is there: setup, pick, battle
/// or over; or, with guests, joined (there's someone else in it), playing
/// (this player is on a side), alone (nobody else is) or ready (every other
/// player on the sides has confirmed the battle).</item>
/// <item>f10, pause: the key, once.</item>
/// <item>type:TEXT: a text typed.</item>
/// </list>
/// </summary>
public sealed class MeleeScript
{
    private sealed record Step(MenuKeys Menu = 0, BattleInput Ship = 0, int Frames = 1, bool Tap = false, string? Until = null,
        string? Typed = null, bool F10 = false, bool Pause = false);

    private static readonly Dictionary<string, MenuKeys> MenuNames = new()
    {
        ["up"] = MenuKeys.Up, ["down"] = MenuKeys.Down, ["menuleft"] = MenuKeys.Left, ["menuright"] = MenuKeys.Right,
        ["select"] = MenuKeys.Select, ["cancel"] = MenuKeys.Cancel, ["delete"] = MenuKeys.Delete, ["pageup"] = MenuKeys.PageUp,
        ["pagedown"] = MenuKeys.PageDown, ["home"] = MenuKeys.Home, ["end"] = MenuKeys.End, ["backspace"] = MenuKeys.Backspace,
    };

    private static readonly Dictionary<string, BattleInput> ShipNames = new()
    {
        ["left"] = BattleInput.Left, ["right"] = BattleInput.Right, ["thrust"] = BattleInput.Thrust, ["back"] = BattleInput.Down,
        ["fire"] = BattleInput.Weapon, ["special"] = BattleInput.Special, ["escape"] = BattleInput.Escape,
    };

    private static readonly Dictionary<string, Func<MeleeSession, bool>> States = new()
    {
        ["setup"] = m => m.Phase == MeleePhase.Setup,
        ["pick"] = m => m.Pick?.State == MeleePickState.Pick,
        ["battle"] = m => m.Fighting,
        ["over"] = m => m.Pick?.State == MeleePickState.Over,
        ["joined"] = m => m.Hosted,
        ["playing"] = m => m.Table.Plays(m.You),
        ["alone"] = m => m.Table.Playing.All(p => p == m.You),
        ["ready"] = m => m.Table.Playing.Any(p => p != m.You) && m.Table.WaitedFor(m.You).Count == 0,
    };

    private readonly IReadOnlyList<Step> _steps;
    private readonly int _keySet;   // whose battle keys its ship's are: MenuInput's 0 or 1
    private int _at, _frame;
    private MenuKeys _menu;
    private BattleInput _ship;

    private MeleeScript(IReadOnlyList<Step> steps, int keySet) => (_steps, _keySet) = (steps, keySet);

    /// <summary>The same script from its start: for another melee.</summary>
    public MeleeScript Afresh() => new(_steps, _keySet);

    /// <summary>Whether every step has been played.</summary>
    public bool Done => _at >= _steps.Count;

    /// <summary>Whether its last step has at least begun: a tap that leaves Super Melee isn't let go of in it.</summary>
    public bool Played => Done || _at == _steps.Count - 1 && _frame > 0;

    /// <summary>The script a text says, for the first player's battle keys or (1) the second's; an <see cref="ArgumentException"/> says what's wrong with one that says none.</summary>
    public static MeleeScript Parse(string text, int keySet = 0)
    {
        var steps = new List<Step>();
        foreach (string raw in text.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (raw.TrimStart() is var typing && typing.StartsWith("type:", StringComparison.Ordinal))
            {
                if (typing.Length == 5)
                    throw new ArgumentException("--melee-script's type: has no text");
                steps.Add(new Step(Typed: typing[5..]));
                continue;
            }
            string part = raw.Trim();
            if (part.StartsWith("until:", StringComparison.Ordinal))
            {
                if (!States.ContainsKey(part[6..]))
                    throw new ArgumentException($"--melee-script's until:STATE is one of {string.Join(", ", States.Keys)}, not \"{part[6..]}\"");
                steps.Add(new Step(Until: part[6..]));
                continue;
            }
            if (part is "f10" or "pause")
            {
                steps.Add(new Step(F10: part == "f10", Pause: part == "pause"));
                continue;
            }
            int colon = part.IndexOf(':');
            int frames = 1;
            if (colon >= 0 && (!int.TryParse(part[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out frames) || frames < 1))
                throw new ArgumentException($"--melee-script's \"{part}\" has no number of frames from 1");
            string names = colon >= 0 ? part[..colon] : part;
            if (names == "none")
            {
                steps.Add(new Step(Frames: frames));
                continue;
            }
            MenuKeys menu = 0;
            BattleInput ship = 0;
            foreach (string name in names.Split('+'))
            {
                if (MenuNames.TryGetValue(name, out var key))
                    menu |= key;
                else if (ShipNames.TryGetValue(name, out var flight))
                    ship |= flight;
                else
                    throw new ArgumentException($"--melee-script has no step \"{name}\" ({string.Join(", ", MenuNames.Keys)}, "
                                                + $"{string.Join(", ", ShipNames.Keys)}, none, until:STATE, f10, pause, type:TEXT)");
            }
            steps.Add(new Step(menu, ship, colon >= 0 ? frames : 2, Tap: colon < 0));
        }
        return new MeleeScript(steps, keySet);
    }

    /// <summary>The frame's keys, given to the melee as a keyboard's would be: before the frame.</summary>
    public void Next(MeleeSession melee)
    {
        if (!melee.Open)
            return;
        while (!Done && _steps[_at].Until is { } state && States[state](melee))
            ++_at;
        if (Done || _steps[_at].Until is not null)
        {
            Hold(melee, 0, 0);
            return;
        }
        var step = _steps[_at];
        bool up = step.Tap && _frame == 1;
        Hold(melee, up ? 0 : step.Menu, up ? 0 : step.Ship);
        if (step.Typed is { } text)
            melee.Input.Type(text);
        if (step.F10)
            melee.AskQuit();
        if (step.Pause)
            melee.TogglePause();
        if (++_frame >= step.Frames)
        {
            _frame = 0;
            ++_at;
        }
    }

    private void Hold(MeleeSession melee, MenuKeys menu, BattleInput ship)
    {
        melee.Input.KeyUp(_menu & ~menu);
        melee.Input.KeyDown(menu & ~_menu);
        melee.Input.BattleKeyUp(_keySet, _ship & ~ship);
        melee.Input.BattleKeyDown(_keySet, ship & ~_ship);
        (_menu, _ship) = (menu, ship);
    }
}
