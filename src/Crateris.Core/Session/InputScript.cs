// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;

namespace Crateris.Core.Session;

/// <summary>
/// Scripted input instead of keys (--script, for tests): steps like
/// "thrust:40,right+thrust:10,down:2,none:20", each held for some frames.
/// left, right, thrust, action, fire, takeoff, special and none are ship
/// input; up, down, select, cancel, pageup, pagedown, menuleft and
/// menuright press a menu key once as their step starts (the orbit menu's,
/// the starbase's, the host's pick screen's in a battle: menuleft and
/// menuright are the menus' left and right, as left and right are the
/// ship's), give opens or closes the giving screen
/// (as T does) then, pause is the host's pause key, and f10 asks "Really
/// Quit?" (F10, stage 6a item 3). guests:N (the host's) waits, with no
/// input, until the game has exactly N guests (<see cref="Guests"/>), so a
/// test's host goes on only once its guests have joined or left. intro:N
/// holds no input for N frames, then waits until the intro plays on this
/// screen (<see cref="IntroPlaying"/>), so a guest's next key reaches an
/// intro that starts at a time the test can't know (a guest new to a game
/// the host loads in the session: stage 6a item 4). type:TEXT types TEXT
/// into the name the in-game Settings have up as its frame starts (stage
/// 6a item 8: no commas or colons in it), the menu keys' select and cancel
/// then keeping or leaving it. starmap:open, starmap:close, autopilot:X:Y
/// (universe units) and autopilot:clear send the star map's messages to
/// the host as their frame starts (stage 6b item 2, until 6b items 3 and 7
/// make the map), one frame each, nothing held.
/// </summary>
public sealed class InputScript
{
    /// <summary>One step: input held for some frames; a menu key is pressed once as the step starts.</summary>
    public sealed record Step(int Frames, ShipInput Input, MenuKey? Key = null, bool Give = false, bool Pause = false, bool Quit = false,
        int? WaitGuests = null, bool WaitIntro = false, string? Typed = null, World.StarMapMessage? Map = null);

    /// <summary>How many guests the game has, for guests:N steps (the host's game sets it); none if not set, so they wait for ever.</summary>
    public Func<int>? Guests { get; set; }

    /// <summary>Whether the intro plays on this screen, for intro:N steps (the player's session sets it); none if not set, so they wait for ever.</summary>
    public Func<bool>? IntroPlaying { get; set; }

    private readonly IReadOnlyList<Step> _steps;
    private int _step;
    private int _frame;

    public InputScript(IReadOnlyList<Step> steps) => _steps = steps;

    public IReadOnlyList<Step> Steps => _steps;

    /// <summary>Whether every step has run.</summary>
    public bool Done
    {
        get
        {
            Skip();
            return _step >= _steps.Count;
        }
    }

    public static InputScript Parse(string text)
    {
        var steps = new List<Step>();
        foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split(':');
            if (kv.Length == 2 && kv[0].Trim() == "guests")
            {
                if (!int.TryParse(kv[1], out int guests) || guests < 0)
                    throw new ArgumentException($"A guests step is guests:N, N a count of guests, not '{part}'");
                steps.Add(new Step(1, ShipInput.None, WaitGuests: guests));
                continue;
            }
            if (kv.Length == 2 && kv[0].Trim() == "intro")
            {
                if (!int.TryParse(kv[1], out int wait) || wait < 1)
                    throw new ArgumentException($"An intro step is intro:N, N its frames (at least one), not '{part}'");
                steps.Add(new Step(wait, ShipInput.None, WaitIntro: true));
                continue;
            }
            // The star map's messages (stage 6b item 2), until the map (6b items 3 and 7): starmap:open and starmap:close,
            // autopilot:X:Y (universe units) and autopilot:clear, each a frame.
            if (kv.Length == 2 && kv[0].Trim() == "starmap")
            {
                var map = kv[1].Trim() switch
                {
                    "open" => World.StarMapMessage.Opened,
                    "close" => World.StarMapMessage.Closed,
                    _ => throw new ArgumentException($"A starmap step is starmap:open or starmap:close, not '{part}'"),
                };
                steps.Add(new Step(1, ShipInput.None, Map: map));
                continue;
            }
            if (kv[0].Trim() == "autopilot")
            {
                if (kv.Length == 2 && kv[1].Trim() == "clear")
                    steps.Add(new Step(1, ShipInput.None, Map: World.StarMapMessage.Clear));
                else if (kv.Length == 3 && int.TryParse(kv[1], out int x) && int.TryParse(kv[2], out int y)
                         && World.StarMapMessage.InUniverse(x, y))
                    steps.Add(new Step(1, ShipInput.None, Map: World.StarMapMessage.Set(x, y)));
                else
                    throw new ArgumentException(
                        $"An autopilot step is autopilot:X:Y (0 to {Uqm.Units.MaxXUniverse}:{Uqm.Units.MaxYUniverse}) or autopilot:clear, not '{part}'");
                continue;
            }
            if (kv.Length == 2 && kv[0].Trim() == "type")
            {
                if (kv[1].Length == 0)
                    throw new ArgumentException($"A type step is type:TEXT, with some text, not '{part}'");
                steps.Add(new Step(1, ShipInput.None, Typed: kv[1]));
                continue;
            }
            if (kv.Length != 2 || !int.TryParse(kv[1], out int frames) || frames < 1)
                throw new ArgumentException($"A script step is name:frames, with at least one frame, not '{part}'");
            var input = ShipInput.None;
            MenuKey? menuKey = null;
            bool give = false, pause = false, quit = false;
            foreach (var key in kv[0].Split('+'))
            {
                if (key.Trim() == "give")
                {
                    give = true;
                    continue;
                }
                // The host's pause key (stage 4a item 10): pauses, or lifts the pause; a guest's does nothing.
                if (key.Trim() == "pause")
                {
                    pause = true;
                    continue;
                }
                // F10: "Really Quit?" (stage 6a item 3).
                if (key.Trim() == "f10")
                {
                    quit = true;
                    continue;
                }
                MenuKey? mk = key.Trim() switch
                {
                    "up" => MenuKey.Up,
                    "down" => MenuKey.Down,
                    "select" => MenuKey.Select,
                    "cancel" => MenuKey.Cancel,
                    "pageup" => MenuKey.PageUp,
                    "pagedown" => MenuKey.PageDown,
                    "menuleft" => MenuKey.Left,
                    "menuright" => MenuKey.Right,
                    _ => null,
                };
                if (mk != null)
                {
                    menuKey = mk;
                    continue;
                }
                input |= key.Trim() switch
                {
                    "left" => ShipInput.Left,
                    "right" => ShipInput.Right,
                    "thrust" => ShipInput.Thrust,
                    "action" => ShipInput.Action,
                    "fire" => ShipInput.Fire,
                    "takeoff" => ShipInput.TakeOff,
                    "special" => ShipInput.Special,
                    "none" => ShipInput.None,
                    var k => throw new ArgumentException($"Unknown input '{k}' in --script"),
                };
            }
            steps.Add(new Step(frames, input, menuKey, give, pause, quit));
        }
        return new InputScript(steps);
    }

    /// <summary>
    /// The next frame's input, and the menu key its step presses if this is
    /// the step's first frame. After the last step, no input.
    /// </summary>
    public ShipInput Next(out MenuKey? press) => Next(out press, out _, out _);

    /// <summary>The next frame's input, as <see cref="Next(out MenuKey?)"/>, and whether its step opens or closes the giving screen.</summary>
    public ShipInput Next(out MenuKey? press, out bool give) => Next(out press, out give, out _);

    /// <summary>The next frame's input, as <see cref="Next(out MenuKey?)"/>, whether its step opens or closes the giving screen, and whether it presses the pause key.</summary>
    public ShipInput Next(out MenuKey? press, out bool give, out bool pause) => Next(out press, out give, out pause, out _);

    /// <summary>The next frame's input, as <see cref="Next(out MenuKey?, out bool, out bool)"/>, and whether its step presses F10.</summary>
    public ShipInput Next(out MenuKey? press, out bool give, out bool pause, out bool quit) =>
        Next(out press, out give, out pause, out quit, out _);

    /// <summary>The next frame's input, as <see cref="Next(out MenuKey?, out bool, out bool, out bool)"/>, and the text its step types.</summary>
    public ShipInput Next(out MenuKey? press, out bool give, out bool pause, out bool quit, out string? typed) =>
        Next(out press, out give, out pause, out quit, out typed, out _);

    /// <summary>The next frame's input, as <see cref="Next(out MenuKey?, out bool, out bool, out bool, out string?)"/>, and the star map message its step sends.</summary>
    public ShipInput Next(out MenuKey? press, out bool give, out bool pause, out bool quit, out string? typed, out World.StarMapMessage? map)
    {
        press = null;
        give = false;
        pause = false;
        quit = false;
        typed = null;
        map = null;
        Skip();
        if (_step >= _steps.Count)
            return ShipInput.None;
        var step = _steps[_step];
        if (_frame++ == 0)
            (press, give, pause, quit, typed, map) = (step.Key, step.Give, step.Pause, step.Quit, step.Typed, step.Map);
        return step.Input;
    }

    private void Skip()
    {
        while (_step < _steps.Count && _frame >= _steps[_step].Frames
               && (_steps[_step].WaitGuests is not int guests || Guests is { } count && count() == guests)
               && (!_steps[_step].WaitIntro || IntroPlaying is { } intro && intro()))
        {
            _step++;
            _frame = 0;
        }
    }
}
